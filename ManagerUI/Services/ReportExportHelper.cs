using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ManagerUI.Services
{
    public static class ReportExportHelper
    {
        public static void ExportToExcelCsv(string filePath, string title, string summary, List<string> columns, List<Dictionary<string, string>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"\"{EscapeCsv(title)}\"");
            foreach (var line in summary.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                sb.AppendLine($"\"{EscapeCsv(line)}\"");
            sb.AppendLine();
            sb.AppendLine(string.Join(",", columns.Select(c => $"\"{EscapeCsv(c)}\"")));

            foreach (var row in rows)
            {
                var values = columns.Select(col => row.TryGetValue(col, out var val) ? $"\"{EscapeCsv(val)}\"" : "\"\"");
                sb.AppendLine(string.Join(",", values));
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        public static void ExportToPdf(string filePath, string title, string summary, List<string> columns, List<Dictionary<string, string>> rows)
        {
            var lines = new List<string>
            {
                title.ToUpperInvariant(),
                new string('=', 88)
            };
            lines.AddRange(summary.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            lines.Add(new string('-', 88));

            int colWidth = Math.Max(10, 88 / Math.Max(1, columns.Count));
            lines.Add(string.Join(" | ", columns.Select(c => PadTrim(c, colWidth))));
            lines.Add(new string('-', 88));

            foreach (var row in rows)
            {
                var cells = columns.Select(c => PadTrim(row.TryGetValue(c, out var v) ? v : "", colWidth));
                lines.Add(string.Join(" | ", cells));
            }

            WriteSimplePdf(filePath, lines);
        }

        private static string EscapeCsv(string s) => (s ?? string.Empty).Replace("\"", "\"\"");

        private static string PadTrim(string s, int width)
        {
            s ??= string.Empty;
            return s.Length > width ? s[..(width - 1)] + "." : s.PadRight(width);
        }

        private static void WriteSimplePdf(string filePath, List<string> lines)
        {
            const int linesPerPage = 44;
            var pages = new List<List<string>>();
            for (int i = 0; i < lines.Count; i += linesPerPage)
                pages.Add(lines.Skip(i).Take(linesPerPage).ToList());
            if (pages.Count == 0) pages.Add(new List<string> { "No data available." });

            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs, Encoding.ASCII);

            var offsets = new List<long> { 0 };
            void WriteAscii(string text) => bw.Write(Encoding.ASCII.GetBytes(text));

            WriteAscii("%PDF-1.4\n");

            int totalPages = pages.Count;
            int fontObjNum = 3 + totalPages * 2;

            // Object 1: Catalog
            offsets.Add(fs.Position);
            WriteAscii("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

            // Object 2: Pages
            var kids = string.Join(" ", Enumerable.Range(0, totalPages).Select(p => $"{3 + p * 2} 0 R"));
            offsets.Add(fs.Position);
            WriteAscii($"2 0 obj\n<< /Type /Pages /Kids [ {kids} ] /Count {totalPages} >>\nendobj\n");

            for (int p = 0; p < totalPages; p++)
            {
                int pageObj = 3 + p * 2;
                int contentObj = pageObj + 1;

                offsets.Add(fs.Position);
                WriteAscii($"{pageObj} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 {fontObjNum} 0 R >> >> /Contents {contentObj} 0 R >>\nendobj\n");

                var streamSb = new StringBuilder();
                streamSb.AppendLine("BT");
                streamSb.AppendLine("/F1 8 Tf");
                int y = 750;
                foreach (var rawLine in pages[p])
                {
                    string safe = new string(rawLine.Select(ch => ch is >= (char)32 and <= (char)126 ? ch : '?').ToArray())
                        .Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
                    streamSb.AppendLine($"1 0 0 1 36 {y} Tm ({safe}) Tj");
                    y -= 15;
                }
                streamSb.AppendLine("ET");
                string streamData = streamSb.ToString();

                offsets.Add(fs.Position);
                WriteAscii($"{contentObj} 0 obj\n<< /Length {streamData.Length} >>\nstream\n{streamData}endstream\nendobj\n");
            }

            offsets.Add(fs.Position);
            WriteAscii($"{fontObjNum} 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n");

            long xrefStart = fs.Position;
            WriteAscii($"xref\n0 {offsets.Count}\n");
            WriteAscii("0000000000 65535 f \n");
            for (int i = 1; i < offsets.Count; i++)
                WriteAscii($"{offsets[i]:D10} 00000 n \n");

            WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefStart}\n%%EOF");
        }
    }
}