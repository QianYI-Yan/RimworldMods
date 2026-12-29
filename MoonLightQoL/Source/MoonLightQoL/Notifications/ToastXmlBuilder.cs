using System;
using System.Collections.Generic;
using System.Text;

namespace MoonLightQoL.Notifications
{
    internal static class ToastXmlBuilder
    {
        public const int MaxToastXmlBytes = 4200;
        public const int MaxTitleChars = 100;
        public const int MaxAttributionChars = 80;

        private const string TruncationSuffix = "…";

        public static string SanitizeXmlText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        builder.Append(c);
                        builder.Append(text[i + 1]);
                        i++;
                    }
                    continue;
                }
                if (char.IsLowSurrogate(c))
                {
                    continue;
                }
                if (c == '\r')
                {
                    builder.Append('\n');
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    continue;
                }
                if (c == '\t' || c == '\n' || (c >= 0x20 && c != '\uFFFE' && c != '\uFFFF'))
                {
                    builder.Append(c);
                }
            }
            return builder.ToString();
        }

        public static string NormalizeSingleLine(string text)
        {
            string sanitized = SanitizeXmlText(text);
            if (sanitized.Length == 0)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(sanitized.Length);
            bool pendingSpace = false;
            for (int i = 0; i < sanitized.Length; i++)
            {
                char c = sanitized[i];
                if (char.IsWhiteSpace(c))
                {
                    if (builder.Length > 0)
                    {
                        pendingSpace = true;
                    }
                    continue;
                }
                if (pendingSpace)
                {
                    builder.Append(' ');
                    pendingSpace = false;
                }
                builder.Append(c);
            }
            return builder.ToString();
        }

        public static string NormalizeMultiline(string text)
        {
            string sanitized = SanitizeXmlText(text);
            if (sanitized.Length == 0)
            {
                return string.Empty;
            }

            string[] rawLines = sanitized.Split('\n');
            List<string> lines = new List<string>(rawLines.Length);
            for (int i = 0; i < rawLines.Length; i++)
            {
                string line = rawLines[i].TrimEnd();
                bool isBlank = string.IsNullOrWhiteSpace(line);
                if (isBlank)
                {
                    if (lines.Count == 0 || lines[lines.Count - 1].Length == 0)
                    {
                        continue;
                    }
                    lines.Add(string.Empty);
                }
                else
                {
                    lines.Add(line);
                }
            }
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }
            return string.Join("\n", lines);
        }

        public static string TruncateSingleLine(string text, int maxChars)
        {
            string normalized = NormalizeSingleLine(text);
            if (maxChars <= 0)
            {
                return string.Empty;
            }
            if (normalized.Length <= maxChars)
            {
                return normalized;
            }
            if (maxChars <= TruncationSuffix.Length)
            {
                return TruncationSuffix.Substring(0, maxChars);
            }
            int cut = maxChars - TruncationSuffix.Length;
            if (cut > 0 && cut < normalized.Length && char.IsLowSurrogate(normalized[cut]))
            {
                cut--;
            }
            if (cut <= 0)
            {
                return TruncationSuffix;
            }
            return normalized.Substring(0, cut).TrimEnd() + TruncationSuffix;
        }

        public static string BuildToastXml(string title, string body, string attribution, bool silent)
        {
            string cleanTitle = TruncateSingleLine(title, MaxTitleChars);
            string cleanBody = NormalizeMultiline(body);
            string cleanAttribution = TruncateSingleLine(attribution, MaxAttributionChars);

            string xml = Compose(cleanTitle, cleanBody, cleanAttribution, silent);
            if (MeasureUtf8Bytes(xml) <= MaxToastXmlBytes)
            {
                return xml;
            }

            string fittedAttribution = FitText(
                cleanAttribution,
                candidate => MeasureUtf8Bytes(Compose(cleanTitle, string.Empty, candidate, silent)) <= MaxToastXmlBytes);
            string fittedBody = FitText(
                cleanBody,
                candidate => MeasureUtf8Bytes(Compose(cleanTitle, candidate, fittedAttribution, silent)) <= MaxToastXmlBytes);
            string fittedTitle = FitText(
                cleanTitle,
                candidate => MeasureUtf8Bytes(Compose(candidate, fittedBody, fittedAttribution, silent)) <= MaxToastXmlBytes);

            xml = Compose(fittedTitle, fittedBody, fittedAttribution, silent);
            if (MeasureUtf8Bytes(xml) <= MaxToastXmlBytes)
            {
                return xml;
            }

            fittedBody = FitText(
                fittedBody,
                candidate => MeasureUtf8Bytes(Compose(fittedTitle, candidate, fittedAttribution, silent)) <= MaxToastXmlBytes);

            xml = Compose(fittedTitle, fittedBody, fittedAttribution, silent);
            if (MeasureUtf8Bytes(xml) <= MaxToastXmlBytes)
            {
                return xml;
            }

            fittedTitle = FitText(
                fittedTitle,
                candidate => MeasureUtf8Bytes(Compose(candidate, string.Empty, string.Empty, silent)) <= MaxToastXmlBytes);
            xml = Compose(fittedTitle, string.Empty, string.Empty, silent);
            if (MeasureUtf8Bytes(xml) > MaxToastXmlBytes)
            {
                xml = Compose(string.Empty, string.Empty, string.Empty, silent);
            }
            return xml;
        }

        private static int MeasureUtf8Bytes(string xml)
        {
            return Encoding.UTF8.GetByteCount(xml ?? string.Empty);
        }

        private static string FitText(string text, Func<string, bool> fits)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            if (fits(text))
            {
                return text;
            }

            List<int> cutPositions = new List<int>();
            cutPositions.Add(0);
            for (int i = 0; i < text.Length;)
            {
                int step = i + 1 < text.Length && char.IsSurrogatePair(text, i) ? 2 : 1;
                i += step;
                cutPositions.Add(i);
            }

            string suffix = TruncationSuffix;
            string best = fits(suffix) ? suffix : string.Empty;
            int low = 0;
            int high = cutPositions.Count - 1;
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                int cut = cutPositions[mid];
                string candidate = cut >= text.Length
                    ? text
                    : text.Substring(0, cut).TrimEnd() + suffix;
                if (fits(candidate))
                {
                    best = candidate;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }
            return best;
        }

        private static string Compose(string title, string body, string attribution, bool silent)
        {
            StringBuilder builder = new StringBuilder(512);
            builder.Append("<toast><visual><binding template=\"ToastGeneric\">");
            builder.Append("<text>").Append(EscapeXml(title)).Append("</text>");
            builder.Append("<text>").Append(EscapeXml(body)).Append("</text>");
            builder.Append("<text placement=\"attribution\">").Append(EscapeXml(attribution)).Append("</text>");
            builder.Append("</binding></visual>");
            if (silent)
            {
                builder.Append("<audio silent=\"true\"/>");
            }
            builder.Append("</toast>");
            return builder.ToString();
        }

        private static string EscapeXml(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            return text
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }
    }
}
