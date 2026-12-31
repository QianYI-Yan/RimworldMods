using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace MoonLightQoL.Notifications
{
    internal enum ToastSendOutcome
    {
        Sent,
        Failed,
        Unsupported
    }

    internal readonly struct ToastSendResult
    {
        public readonly ToastSendOutcome Outcome;
        public readonly string Error;

        private ToastSendResult(ToastSendOutcome outcome, string error)
        {
            Outcome = outcome;
            Error = error ?? string.Empty;
        }

        public bool IsSuccess => Outcome == ToastSendOutcome.Sent;
        public bool IsUnsupported => Outcome == ToastSendOutcome.Unsupported;

        public static ToastSendResult Sent()
        {
            return new ToastSendResult(ToastSendOutcome.Sent, string.Empty);
        }

        public static ToastSendResult Failed(string error)
        {
            return new ToastSendResult(ToastSendOutcome.Failed, string.IsNullOrEmpty(error) ? "Unknown error" : error);
        }

        public static ToastSendResult Unsupported()
        {
            return new ToastSendResult(ToastSendOutcome.Unsupported, string.Empty);
        }
    }

    /// <summary>
    /// 进程内原生 WinRT COM Toast 引擎：不依赖外部 exe、WinRT SDK DLL 或命名管道。
    /// </summary>
    internal static class WinRtToastNative
    {
        private const int RoInitMultiThreaded = 1;
        private const int RpcEChangedMode = unchecked((int)0x80010106);
        private const int InitializeRetryIntervalMilliseconds = 30000;

        private const string ToastManagerClassName = "Windows.UI.Notifications.ToastNotificationManager";
        private const string XmlDocumentClassName = "Windows.Data.Xml.Dom.XmlDocument";
        private const string ToastNotificationClassName = "Windows.UI.Notifications.ToastNotification";

        private static readonly Guid IidActivationFactory = new Guid("00000035-0000-0000-C000-000000000046");
        private static readonly Guid IidToastNotificationManagerStatics = new Guid("50ac103f-d235-4598-bbef-98fe4d1a3ad4");
        private static readonly Guid IidToastNotificationFactory = new Guid("04124b20-82c6-4229-b109-fd9ed4662b53");
        private static readonly Guid IidXmlDocument = new Guid("f7f3a506-1e87-42d6-bcfb-b8c809fa5494");
        private static readonly Guid IidXmlDocumentIO = new Guid("6cd0e74e-ee65-4489-9ebf-ca43e87ba637");

        private const int MaxQueueLength = 128;

        private static readonly BlockingCollection<WorkItem> Queue = new BlockingCollection<WorkItem>(MaxQueueLength);
        private static readonly object WorkerLock = new object();
        private static bool workerStarted;
        private static volatile bool shuttingDown;
        private static Thread workerThread;
        private static IntPtr toastNotifier;
        private static string initializationError;
        private static long lastInitializeAttemptMs = -InitializeRetryIntervalMilliseconds;

        [ThreadStatic]
        private static bool roInitialized;

        public static bool IsSupportedPlatform => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        public static void EnqueueToast(string xml, Action<ToastSendResult> callback = null, bool forceReinitialize = false)
        {
            if (!IsSupportedPlatform)
            {
                callback?.Invoke(ToastSendResult.Unsupported());
                return;
            }
            if (string.IsNullOrEmpty(xml))
            {
                callback?.Invoke(ToastSendResult.Failed("Toast XML is empty."));
                return;
            }
            if (shuttingDown)
            {
                callback?.Invoke(ToastSendResult.Failed("Toast runtime is shutting down."));
                return;
            }

            EnsureWorkerStarted();
            try
            {
                if (!Queue.TryAdd(new WorkItem(xml, callback, forceReinitialize)))
                {
                    callback?.Invoke(ToastSendResult.Failed("Toast queue is full."));
                }
            }
            catch (InvalidOperationException)
            {
                callback?.Invoke(ToastSendResult.Failed("Toast runtime is shutting down."));
            }
        }

        public static void Shutdown()
        {
            Thread toJoin = null;
            lock (WorkerLock)
            {
                if (shuttingDown)
                {
                    return;
                }
                shuttingDown = true;
                try
                {
                    Queue.CompleteAdding();
                }
                catch
                {
                    // ignore
                }
                toJoin = workerThread;
            }
            if (toJoin != null && toJoin.IsAlive && !ReferenceEquals(toJoin, Thread.CurrentThread))
            {
                try
                {
                    toJoin.Join(1500);
                }
                catch
                {
                    // ignore
                }
            }
        }

        private static void EnsureWorkerStarted()
        {
            lock (WorkerLock)
            {
                if (workerStarted || shuttingDown)
                {
                    return;
                }
                Thread worker = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = "MoonLightQoL-WinRT-Toast"
                };
                worker.Start();
                workerThread = worker;
                workerStarted = true;
            }
        }

        private static void WorkerLoop()
        {
            try
            {
                foreach (WorkItem item in Queue.GetConsumingEnumerable())
                {
                    bool initialized = toastNotifier != IntPtr.Zero && string.IsNullOrEmpty(initializationError);
                    if (!initialized || item.ForceReinitialize)
                    {
                        long now = Environment.TickCount64;
                        bool shouldAttempt = item.ForceReinitialize
                            || now - lastInitializeAttemptMs >= InitializeRetryIntervalMilliseconds;
                        if (shouldAttempt)
                        {
                            TryInitializeRuntime(now);
                        }
                    }

                    ToastSendResult result;
                    if (toastNotifier == IntPtr.Zero || !string.IsNullOrEmpty(initializationError))
                    {
                        result = ToastSendResult.Failed(string.IsNullOrEmpty(initializationError)
                            ? "Toast runtime is not initialized."
                            : initializationError);
                    }
                    else
                    {
                        try
                        {
                            ShowToastInternal(item.Xml);
                            result = ToastSendResult.Sent();
                        }
                        catch (Exception exception)
                        {
                            SafeReleaseCom(ref toastNotifier);
                            initializationError = exception.Message;
                            lastInitializeAttemptMs = Environment.TickCount64;
                            result = ToastSendResult.Failed(exception.Message);
                        }
                    }

                    if (item.Callback != null)
                    {
                        try
                        {
                            item.Callback(result);
                        }
                        catch
                        {
                            // 回调只更新纯数据结构；异常不应影响后续通知发送。
                        }
                    }
                }
            }
            finally
            {
                SafeReleaseCom(ref toastNotifier);
                if (roInitialized)
                {
                    roInitialized = false;
                    try
                    {
                        RoUninitialize();
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }
        }

        private static void TryInitializeRuntime(long now)
        {
            lastInitializeAttemptMs = now;
            SafeReleaseCom(ref toastNotifier);
            initializationError = null;
            try
            {
                InitializeRuntime();
            }
            catch (Exception exception)
            {
                initializationError = exception.Message;
                SafeReleaseCom(ref toastNotifier);
            }
            if (toastNotifier == IntPtr.Zero && string.IsNullOrEmpty(initializationError))
            {
                initializationError = "ToastNotifier is not initialized.";
            }
        }

        private static void InitializeRuntime()
        {
            initializationError = null;
            toastNotifier = IntPtr.Zero;
            if (!roInitialized)
            {
                int initResult = RoInitialize(RoInitMultiThreaded);
                if (initResult < 0 && initResult != RpcEChangedMode)
                {
                    ThrowIfFailed(initResult, "RoInitialize");
                }
                roInitialized = true;
            }

            string executablePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executablePath))
            {
                initializationError = "AUMID registration failed: executable path is unavailable.";
                return;
            }
            if (!AumidRegistration.EnsureRegistered(AumidRegistration.AppUserModelId, executablePath, out string registrationError))
            {
                initializationError = "AUMID registration failed: "
                    + (string.IsNullOrEmpty(registrationError) ? "unknown error" : registrationError);
                return;
            }

            IntPtr managerClassHString = IntPtr.Zero;
            IntPtr managerFactory = IntPtr.Zero;
            IntPtr aumidHString = IntPtr.Zero;
            try
            {
                managerClassHString = CreateHString(ToastManagerClassName);
                Guid managerIid = IidToastNotificationManagerStatics;
                ThrowIfFailed(
                    RoGetActivationFactory(managerClassHString, ref managerIid, out managerFactory),
                    "RoGetActivationFactory(ToastNotificationManager)");

                aumidHString = CreateHString(AumidRegistration.AppUserModelId);
                ThrowIfFailed(
                    CreateToastNotifierWithId(managerFactory, aumidHString, out toastNotifier),
                    "IToastNotificationManagerStatics.CreateToastNotifierWithId");

                if (toastNotifier == IntPtr.Zero)
                {
                    throw new InvalidOperationException("ToastNotifier creation returned a null interface.");
                }
            }
            finally
            {
                SafeDeleteHString(ref aumidHString);
                SafeReleaseCom(ref managerFactory);
                SafeDeleteHString(ref managerClassHString);
            }
        }

        private static void ShowToastInternal(string xml)
        {
            if (toastNotifier == IntPtr.Zero)
            {
                throw new InvalidOperationException("ToastNotifier is not initialized.");
            }

            IntPtr xmlClassHString = IntPtr.Zero;
            IntPtr xmlFactory = IntPtr.Zero;
            IntPtr xmlDocumentObject = IntPtr.Zero;
            IntPtr xmlDocumentIO = IntPtr.Zero;
            IntPtr xmlDocument = IntPtr.Zero;
            IntPtr xmlHString = IntPtr.Zero;
            IntPtr toastClassHString = IntPtr.Zero;
            IntPtr toastFactory = IntPtr.Zero;
            IntPtr toastNotification = IntPtr.Zero;
            try
            {
                xmlClassHString = CreateHString(XmlDocumentClassName);
                Guid activationIid = IidActivationFactory;
                ThrowIfFailed(
                    RoGetActivationFactory(xmlClassHString, ref activationIid, out xmlFactory),
                    "RoGetActivationFactory(XmlDocument)");
                ThrowIfFailed(
                    ActivateInstance(xmlFactory, out xmlDocumentObject),
                    "IActivationFactory.ActivateInstance(XmlDocument)");
                SafeReleaseCom(ref xmlFactory);
                SafeDeleteHString(ref xmlClassHString);

                Guid xmlIoIid = IidXmlDocumentIO;
                ThrowIfFailed(
                    QueryInterface(xmlDocumentObject, ref xmlIoIid, out xmlDocumentIO),
                    "QueryInterface(IXmlDocumentIO)");
                xmlHString = CreateHString(xml);
                ThrowIfFailed(
                    LoadXml(xmlDocumentIO, xmlHString),
                    "IXmlDocumentIO.LoadXml");
                SafeDeleteHString(ref xmlHString);
                SafeReleaseCom(ref xmlDocumentIO);

                Guid xmlDocumentIid = IidXmlDocument;
                ThrowIfFailed(
                    QueryInterface(xmlDocumentObject, ref xmlDocumentIid, out xmlDocument),
                    "QueryInterface(IXmlDocument)");

                toastClassHString = CreateHString(ToastNotificationClassName);
                Guid toastFactoryIid = IidToastNotificationFactory;
                ThrowIfFailed(
                    RoGetActivationFactory(toastClassHString, ref toastFactoryIid, out toastFactory),
                    "RoGetActivationFactory(ToastNotification)");
                ThrowIfFailed(
                    CreateToastNotification(toastFactory, xmlDocument, out toastNotification),
                    "IToastNotificationFactory.CreateToastNotification");
                SafeReleaseCom(ref toastFactory);

                ThrowIfFailed(
                    Show(toastNotifier, toastNotification),
                    "IToastNotifier.Show");
            }
            finally
            {
                SafeReleaseCom(ref toastNotification);
                SafeReleaseCom(ref toastFactory);
                SafeDeleteHString(ref toastClassHString);
                SafeReleaseCom(ref xmlDocument);
                SafeReleaseCom(ref xmlDocumentIO);
                SafeDeleteHString(ref xmlHString);
                SafeReleaseCom(ref xmlDocumentObject);
                SafeReleaseCom(ref xmlFactory);
                SafeDeleteHString(ref xmlClassHString);
            }
        }

        private static IntPtr CreateHString(string value)
        {
            string text = value ?? string.Empty;
            int result = WindowsCreateString(text, (uint)text.Length, out IntPtr hstring);
            ThrowIfFailed(result, "WindowsCreateString");
            return hstring;
        }

        private static void SafeDeleteHString(ref IntPtr hstring)
        {
            if (hstring == IntPtr.Zero)
            {
                return;
            }
            IntPtr pointer = hstring;
            hstring = IntPtr.Zero;
            try
            {
                WindowsDeleteString(pointer);
            }
            catch
            {
                // 忽略释放异常，避免掩盖真正的调用错误。
            }
        }

        private static void SafeReleaseCom(ref IntPtr comObject)
        {
            if (comObject == IntPtr.Zero)
            {
                return;
            }
            IntPtr pointer = comObject;
            comObject = IntPtr.Zero;
            try
            {
                ReleaseDelegate release = GetVTableDelegate<ReleaseDelegate>(pointer, 2);
                release(pointer);
            }
            catch
            {
                // 忽略释放异常。
            }
        }

        private static TDelegate GetVTableDelegate<TDelegate>(IntPtr comObject, int slot) where TDelegate : Delegate
        {
            IntPtr vtable = Marshal.ReadIntPtr(comObject);
            IntPtr functionPointer = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer<TDelegate>(functionPointer);
        }

        private static int QueryInterface(IntPtr comObject, ref Guid iid, out IntPtr result)
        {
            QueryInterfaceDelegate query = GetVTableDelegate<QueryInterfaceDelegate>(comObject, 0);
            return query(comObject, ref iid, out result);
        }

        private static int ActivateInstance(IntPtr factory, out IntPtr instance)
        {
            ActivateInstanceDelegate activate = GetVTableDelegate<ActivateInstanceDelegate>(factory, 6);
            return activate(factory, out instance);
        }

        private static int CreateToastNotifierWithId(IntPtr managerFactory, IntPtr appIdHString, out IntPtr notifier)
        {
            CreateToastNotifierWithIdDelegate create = GetVTableDelegate<CreateToastNotifierWithIdDelegate>(managerFactory, 7);
            return create(managerFactory, appIdHString, out notifier);
        }

        private static int LoadXml(IntPtr xmlDocumentIO, IntPtr xmlHString)
        {
            LoadXmlDelegate load = GetVTableDelegate<LoadXmlDelegate>(xmlDocumentIO, 6);
            return load(xmlDocumentIO, xmlHString);
        }

        private static int CreateToastNotification(IntPtr toastFactory, IntPtr xmlDocument, out IntPtr notification)
        {
            CreateToastNotificationDelegate create = GetVTableDelegate<CreateToastNotificationDelegate>(toastFactory, 6);
            return create(toastFactory, xmlDocument, out notification);
        }

        private static int Show(IntPtr notifier, IntPtr notification)
        {
            ShowDelegate show = GetVTableDelegate<ShowDelegate>(notifier, 6);
            return show(notifier, notification);
        }

        private static void ThrowIfFailed(int hresult, string operation)
        {
            if (hresult >= 0)
            {
                return;
            }
            string detail = string.Empty;
            try
            {
                detail = Marshal.GetExceptionForHR(hresult)?.Message ?? string.Empty;
            }
            catch
            {
                // 仅用于错误描述。
            }
            throw new InvalidOperationException(
                operation + " failed (0x" + hresult.ToString("X8") + ")" + (string.IsNullOrEmpty(detail) ? string.Empty : ": " + detail));
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint ReleaseDelegate(IntPtr thisPointer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryInterfaceDelegate(IntPtr thisPointer, ref Guid iid, out IntPtr result);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ActivateInstanceDelegate(IntPtr thisPointer, out IntPtr instance);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateToastNotifierWithIdDelegate(IntPtr thisPointer, IntPtr applicationId, out IntPtr notifier);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int LoadXmlDelegate(IntPtr thisPointer, IntPtr xml);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CreateToastNotificationDelegate(IntPtr thisPointer, IntPtr xmlDocument, out IntPtr notification);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ShowDelegate(IntPtr thisPointer, IntPtr notification);

        private sealed class WorkItem
        {
            public readonly string Xml;
            public readonly Action<ToastSendResult> Callback;
            public readonly bool ForceReinitialize;

            public WorkItem(string xml, Action<ToastSendResult> callback, bool forceReinitialize)
            {
                Xml = xml;
                Callback = callback;
                ForceReinitialize = forceReinitialize;
            }
        }

        [DllImport("combase.dll", ExactSpelling = true)]
        private static extern int RoInitialize(int initType);

        [DllImport("combase.dll", ExactSpelling = true)]
        private static extern void RoUninitialize();

        [DllImport("combase.dll", ExactSpelling = true)]
        private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);

        [DllImport("combase.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string sourceString, uint length, out IntPtr hstring);

        [DllImport("combase.dll", ExactSpelling = true)]
        private static extern int WindowsDeleteString(IntPtr hstring);
    }
}
