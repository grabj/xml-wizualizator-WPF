using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace XmlWizualizator.Helpers
{
    internal static class HelperBase64
    {
        public static List<(string Base64Data, string? FileNameHint)> FindBase64Candidates(string xmlContent, bool includeSignatures)
        {
            var result = new List<(string Base64Data, string? FileNameHint)>();

            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(xmlContent);

                var nodes = doc.GetElementsByTagName("*").Cast<XmlElement>();
                foreach (var element in nodes)
                {
                    var localName = element.LocalName;

                    if (!includeSignatures && IsInsideXmlDigitalSignature(element))
                        continue;

                    if (localName.Equals("DigestValue", StringComparison.OrdinalIgnoreCase) ||
                        localName.Equals("SignatureValue", StringComparison.OrdinalIgnoreCase) ||
                        localName.Equals("X509Certificate", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string text = (element.InnerText ?? string.Empty).Trim();
                    if (text.Length < 120)
                        continue;

                    bool hasBase64Hint = element.Attributes.Cast<XmlAttribute>().Any(a =>
                        a.Value.Contains("base64", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("kodowanie", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("encoding", StringComparison.OrdinalIgnoreCase));

                    if (!hasBase64Hint && !LooksLikeBase64(text))
                        continue;

                    string? fileNameHint = GetFileNameHintFromElementOrAncestors(element);
                    result.Add((text, fileNameHint));
                }
            }
            catch
            {
            }

            if (result.Count == 0)
            {
                var regex = new Regex(@"(?<![A-Za-z0-9+/=])(?:[A-Za-z0-9+/]{4}){40,}(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?(?![A-Zazez0-9+/=])",
                    RegexOptions.Compiled | RegexOptions.Singleline);

                var xmlForRegex = includeSignatures
                    ? xmlContent
                    : RemoveXmlSignatureBlocks(xmlContent);

                foreach (Match match in regex.Matches(xmlForRegex))
                {
                    if (match.Success && match.Value.Length >= 160)
                    {
                        result.Add((match.Value, null));
                    }
                }
            }

            return result
                .GroupBy(x => NormalizeBase64(x.Base64Data))
                .Select(g => g.First())
                .ToList();
        }

        public static bool TryDecodeBase64(string value, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            var normalized = NormalizeBase64(value);
            if (string.IsNullOrEmpty(normalized))
                return false;

            int mod = normalized.Length % 4;
            if (mod != 0)
            {
                normalized = normalized.PadRight(normalized.Length + (4 - mod), '=');
            }

            try
            {
                bytes = Convert.FromBase64String(normalized);
                return bytes.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public static string DetectFileExtension(byte[] bytes)
        {
            if (bytes.Length >= 4 &&
                bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46) return ".pdf";

            if (bytes.Length >= 3 &&
                bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return ".jpg";

            if (bytes.Length >= 8 &&
                bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return ".png";

            if (bytes.Length >= 6 &&
                bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46) return ".gif";

            if (bytes.Length >= 4 &&
                bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04)
            {
                return DetectOpenXmlExtension(bytes) ?? ".zip";
            }

            if (bytes.Length >= 8 &&
                bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0 &&
                bytes[4] == 0xA1 && bytes[5] == 0xB1 && bytes[6] == 0x1A && bytes[7] == 0xE1)
            {
                return DetectCompoundOfficeExtension(bytes) ?? ".bin";
            }

            return ".bin";
        }

        public static string BuildOutputFileName(string? hint, string xmlBaseName, int index, string extension)
        {
            string name = string.IsNullOrWhiteSpace(hint)
                ? $"{xmlBaseName}_zalacznik_{index}"
                : hint.Trim();

            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalidChar, '_');
            }

            if (string.IsNullOrWhiteSpace(Path.GetExtension(name)))
            {
                name += extension;
            }

            return name;
        }

        public static string BuildSafeBaseNameFromXmlPath(string xmlPath)
        {
            string baseName = Path.GetFileNameWithoutExtension(xmlPath);
            baseName = baseName.Replace('.', '_');

            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                baseName = baseName.Replace(invalidChar, '_');
            }

            return baseName;
        }

        public static string GetUniquePath(string path)
        {
            if (!File.Exists(path))
                return path;

            string directory = Path.GetDirectoryName(path)!;
            string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);

            int counter = 1;
            while (true)
            {
                string candidatePath = Path.Combine(directory, $"{fileNameWithoutExtension} ({counter}){extension}");
                if (!File.Exists(candidatePath))
                    return candidatePath;

                counter++;
            }
        }

        private static string? GetFileNameHintFromElementOrAncestors(XmlElement element)
        {
            XmlNode? node = element;

            while (node is XmlElement current)
            {
                var attr = current.Attributes.Cast<XmlAttribute>()
                    .FirstOrDefault(a =>
                        a.Name.Contains("nazwaPliku", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("filename", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Contains("fileName", StringComparison.OrdinalIgnoreCase) ||
                        a.Name.Equals("name", StringComparison.OrdinalIgnoreCase));

                if (attr != null && !string.IsNullOrWhiteSpace(attr.Value))
                    return Path.GetFileName(attr.Value.Trim());

                node = current.ParentNode;
            }

            return null;
        }

        private static bool LooksLikeBase64(string value)
        {
            var normalized = NormalizeBase64(value);
            if (normalized.Length < 120)
                return false;

            if (!Regex.IsMatch(normalized, @"^[A-Za-z0-9+/]+={0,2}$"))
                return false;

            return normalized.Length % 4 == 0 || normalized.Length % 4 == 2 || normalized.Length % 4 == 3;
        }

        private static string NormalizeBase64(string value)
        {
            return Regex.Replace(value ?? string.Empty, @"\s+", string.Empty);
        }

        private static bool IsInsideXmlDigitalSignature(XmlElement element)
        {
            XmlNode? node = element;
            while (node is XmlElement current)
            {
                if (current.LocalName.Equals("Signature", StringComparison.OrdinalIgnoreCase))
                    return true;

                node = current.ParentNode;
            }

            return false;
        }

        private static string RemoveXmlSignatureBlocks(string xmlContent)
        {
            if (string.IsNullOrWhiteSpace(xmlContent))
                return xmlContent;

            return Regex.Replace(
                xmlContent,
                @"<(?:(?:\w+):)?Signature\b[^>]*>.*?</(?:(?:\w+):)?Signature>",
                string.Empty,
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
        }

        private static string? DetectOpenXmlExtension(byte[] bytes)
        {
            try
            {
                using var ms = new MemoryStream(bytes, writable: false);
                using var archive = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: false);

                bool HasEntry(string path) =>
                    archive.Entries.Any(e => e.FullName.Equals(path, StringComparison.OrdinalIgnoreCase));

                string? contentTypes = ReadZipEntryText(archive, "[Content_Types].xml");

                if (!string.IsNullOrEmpty(contentTypes))
                {
                    if (contentTypes.Contains("wordprocessingml.template.macroEnabledTemplate.main+xml", StringComparison.OrdinalIgnoreCase)) return ".dotm";
                    if (contentTypes.Contains("wordprocessingml.template.main+xml", StringComparison.OrdinalIgnoreCase)) return ".dotx";
                    if (contentTypes.Contains("wordprocessingml.document.macroEnabled.main+xml", StringComparison.OrdinalIgnoreCase)) return ".docm";
                    if (contentTypes.Contains("wordprocessingml.document.main+xml", StringComparison.OrdinalIgnoreCase)) return ".docx";

                    if (contentTypes.Contains("spreadsheetml.template.macroEnabled.main+xml", StringComparison.OrdinalIgnoreCase)) return ".xltm";
                    if (contentTypes.Contains("spreadsheetml.template.main+xml", StringComparison.OrdinalIgnoreCase)) return ".xltx";
                    if (contentTypes.Contains("spreadsheetml.sheet.macroEnabled.main+xml", StringComparison.OrdinalIgnoreCase)) return ".xlsm";
                    if (contentTypes.Contains("spreadsheetml.sheet.main+xml", StringComparison.OrdinalIgnoreCase)) return ".xlsx";

                    if (contentTypes.Contains("presentationml.template.macroEnabled.main+xml", StringComparison.OrdinalIgnoreCase)) return ".potm";
                    if (contentTypes.Contains("presentationml.template.main+xml", StringComparison.OrdinalIgnoreCase)) return ".potx";
                    if (contentTypes.Contains("presentationml.presentation.macroEnabled.main+xml", StringComparison.OrdinalIgnoreCase)) return ".pptm";
                    if (contentTypes.Contains("presentationml.presentation.main+xml", StringComparison.OrdinalIgnoreCase)) return ".pptx";
                }

                if (HasEntry("word/document.xml")) return ".docx";
                if (HasEntry("xl/workbook.xml")) return ".xlsx";
                if (HasEntry("ppt/presentation.xml")) return ".pptx";
            }
            catch
            {
            }

            return null;
        }

        private static string? DetectCompoundOfficeExtension(byte[] bytes)
        {
            if (ContainsAsciiOrUtf16(bytes, "__substg1.0_1000") ||
                ContainsAsciiOrUtf16(bytes, "__nameid_version1.0"))
            {
                return ".msg";
            }

            if (ContainsAsciiOrUtf16(bytes, "WordDocument")) return ".doc";
            if (ContainsAsciiOrUtf16(bytes, "Workbook") || ContainsAsciiOrUtf16(bytes, "Book")) return ".xls";
            if (ContainsAsciiOrUtf16(bytes, "PowerPoint Document")) return ".ppt";

            return null;
        }

        private static string? ReadZipEntryText(ZipArchive archive, string entryName)
        {
            var entry = archive.Entries.FirstOrDefault(e =>
                e.FullName.Equals(entryName, StringComparison.OrdinalIgnoreCase));

            if (entry == null)
                return null;

            using var stream = entry.Open();
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }

        private static bool ContainsAsciiOrUtf16(byte[] data, string marker)
        {
            if (string.IsNullOrEmpty(marker) || data.Length == 0)
                return false;

            var ascii = Encoding.ASCII.GetBytes(marker);
            var utf16 = Encoding.Unicode.GetBytes(marker);

            return IndexOf(data, ascii) >= 0 || IndexOf(data, utf16) >= 0;
        }

        private static int IndexOf(byte[] sourceBytes, byte[] patternBytes)
        {
            if (patternBytes.Length == 0 || sourceBytes.Length < patternBytes.Length)
                return -1;

            for (int startIndex = 0; startIndex <= sourceBytes.Length - patternBytes.Length; startIndex++)
            {
                bool isMatch = true;

                for (int offset = 0; offset < patternBytes.Length; offset++)
                {
                    if (sourceBytes[startIndex + offset] != patternBytes[offset])
                    {
                        isMatch = false;
                        break;
                    }
                }

                if (isMatch)
                    return startIndex;
            }

            return -1;
        }
    }
}