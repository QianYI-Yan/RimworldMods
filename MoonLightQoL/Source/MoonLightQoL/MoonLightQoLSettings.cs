using System;
using Verse;

namespace MoonLightQoL
{
    public enum UiVisualStyle
    {
        MaterialDesign3 = 0,
        Windows10Dark = 1
    }

    public class MoonLightQoLSettings : ModSettings
    {
        public bool enableStorageResetGizmo = true;
        public bool disableDevPseudoTranslation = false;
        public bool skipUploadWait = false;
        public bool forceWorkshopUpload = false;
        public bool spaceOnlyPauses = false;
        public bool enableUiAnimations = true;
        public bool confirmAltF4Quit = true;

        // ── 系统通知（进程内原生 WinRT Toast）──
        public bool enableWindowsNotifications = false;
        public bool notifyOnlyWhenUnfocused = true;
        public bool enableLetterPush = true;
        public bool enableMessagePush = true;
        public bool letterPushThreat = true;
        public bool letterPushQuest = true;
        public bool letterPushGrowth = true;
        public bool letterPushOther = true;
        public bool messagePushThreat = true;
        public bool messagePushNegative = true;
        public bool messagePushPositive = true;
        public bool messagePushNeutral = true;
        /// <summary>通知合并窗口（秒）：0 / 1 / 2 / 5。</summary>
        public int notificationMergeWindowOption = 2;
        public bool notificationShortTimeDedup = false;
        public bool notificationMuteNonThreat = false;

        public string uiStyle = "MD3";

        public static int NormalizeNotificationMergeWindowOption(int seconds)
        {
            switch (seconds)
            {
                case 0:
                case 1:
                case 2:
                case 5:
                    return seconds;
                default:
                    return 2;
            }
        }

        public int NotificationMergeWindowSeconds => NormalizeNotificationMergeWindowOption(notificationMergeWindowOption);

        public int NotificationMergeWindowMilliseconds => NotificationMergeWindowSeconds * 1000;

        public void ResetNotificationDefaults()
        {
            enableWindowsNotifications = false;
            notifyOnlyWhenUnfocused = true;
            enableLetterPush = true;
            enableMessagePush = true;
            letterPushThreat = true;
            letterPushQuest = true;
            letterPushGrowth = true;
            letterPushOther = true;
            messagePushThreat = true;
            messagePushNegative = true;
            messagePushPositive = true;
            messagePushNeutral = true;
            notificationMergeWindowOption = 2;
            notificationShortTimeDedup = false;
            notificationMuteNonThreat = false;
        }

        public UiVisualStyle UiStyle
        {
            get
            {
                if (string.Equals(uiStyle, "Win10", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Windows10", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Windows10Dark", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Fluent", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "FluentDesign", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(uiStyle, "Fluent2", StringComparison.OrdinalIgnoreCase))
                {
                    return UiVisualStyle.Windows10Dark;
                }
                return UiVisualStyle.MaterialDesign3;
            }
            set
            {
                uiStyle = value == UiVisualStyle.Windows10Dark ? "Win10" : "MD3";
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableStorageResetGizmo, "enableStorageResetGizmo", true);
            Scribe_Values.Look(ref disableDevPseudoTranslation, "disableDevPseudoTranslation", false);
            Scribe_Values.Look(ref skipUploadWait, "skipUploadWait", false);
            Scribe_Values.Look(ref forceWorkshopUpload, "forceWorkshopUpload", false);
            Scribe_Values.Look(ref spaceOnlyPauses, "spaceOnlyPauses", false);
            Scribe_Values.Look(ref enableUiAnimations, "enableUiAnimations", true);
            Scribe_Values.Look(ref confirmAltF4Quit, "confirmAltF4Quit", true);
            Scribe_Values.Look(ref enableWindowsNotifications, "enableWindowsNotifications", false);
            Scribe_Values.Look(ref notifyOnlyWhenUnfocused, "notifyOnlyWhenUnfocused", true);
            Scribe_Values.Look(ref enableLetterPush, "enableLetterPush", true);
            Scribe_Values.Look(ref enableMessagePush, "enableMessagePush", true);
            Scribe_Values.Look(ref letterPushThreat, "letterPushThreat", true);
            Scribe_Values.Look(ref letterPushQuest, "letterPushQuest", true);
            Scribe_Values.Look(ref letterPushGrowth, "letterPushGrowth", true);
            Scribe_Values.Look(ref letterPushOther, "letterPushOther", true);
            Scribe_Values.Look(ref messagePushThreat, "messagePushThreat", true);
            Scribe_Values.Look(ref messagePushNegative, "messagePushNegative", true);
            Scribe_Values.Look(ref messagePushPositive, "messagePushPositive", true);
            Scribe_Values.Look(ref messagePushNeutral, "messagePushNeutral", true);
            Scribe_Values.Look(ref notificationMergeWindowOption, "notificationMergeWindowOption", 2);
            Scribe_Values.Look(ref notificationShortTimeDedup, "notificationShortTimeDedup", false);
            Scribe_Values.Look(ref notificationMuteNonThreat, "notificationMuteNonThreat", false);
            notificationMergeWindowOption = NormalizeNotificationMergeWindowOption(notificationMergeWindowOption);
            Scribe_Values.Look(ref uiStyle, "uiStyle", "MD3");
            if (string.IsNullOrEmpty(uiStyle))
            {
                uiStyle = "MD3";
            }
        }
    }
}
