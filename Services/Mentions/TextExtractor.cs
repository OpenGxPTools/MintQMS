using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using OpenQMS.Models;

namespace OpenQMS.Services.Mentions;

/// <summary>
/// Reads the text of a stored file for the document-mentions search (1.7.0): PDF (iText), Office Open XML
/// (.docx .xlsx .pptx) and OpenDocument (.odt .ods .odp) — read as ZIP archives of XML, no extra library — and .csv.
/// Everything else (images, scanned PDFs, old .doc/.xls/.ppt, .zip) is reported as not searched, with the reason.
/// Safety limits: file size (the upload limit), unpacked size and entry count of ZIP-based files, extracted text
/// length and reading time; a file over a limit is "Unreadable" — the upload itself is never affected.
/// </summary>
public static class TextExtractor
{
    public const long MaxFileBytes = UploadRules.MaxBytes;           // 25 MB, the upload limit
    public const long MaxUnpackedBytes = 100L * 1024 * 1024;          // ZIP-based files: total XML read
    public const int MaxEntries = 5000;                               // ZIP-based files: entries in the archive
    public const int MaxTextChars = 5 * 1024 * 1024;                  // extracted text kept
    public static TimeSpan MaxTime = TimeSpan.FromSeconds(20);        // per file

    public sealed record Result(FileTextStatus Status, string? Text);

    static readonly HashSet<string> Ooxml = new(StringComparer.OrdinalIgnoreCase) { ".docx", ".xlsx", ".pptx" };
    static readonly HashSet<string> Odf = new(StringComparer.OrdinalIgnoreCase) { ".odt", ".ods", ".odp" };

    /// <summary>True for the file types whose text is read.</summary>
    public static bool Reads(string? extension) =>
        extension != null && (extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) || Ooxml.Contains(extension)
                              || Odf.Contains(extension) || extension.Equals(".csv", StringComparison.OrdinalIgnoreCase));

    public static Result Extract(byte[]? content, string? fileName)
    {
        if (content == null) return new(FileTextStatus.Missing, null);
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (!Reads(ext)) return new(FileTextStatus.Unsupported, null);
        if (content.LongLength > MaxFileBytes) return new(FileTextStatus.TooLarge, null);
        var clock = Stopwatch.StartNew();
        try
        {
            string raw = ext switch
            {
                ".pdf" => Pdf(content, clock),
                ".csv" => Decode(content),
                _ when Ooxml.Contains(ext) => ZipXml(content, ext, clock),
                _ => ZipXml(content, ext, clock)
            };
            var text = Normalise(raw);
            if (text.Length > MaxTextChars) text = text[..MaxTextChars];
            return string.IsNullOrWhiteSpace(text) ? new(FileTextStatus.NoText, null) : new(FileTextStatus.Indexed, text);
        }
        catch (Exception)
        {
            // damaged, password-protected, over a limit or too slow: not searched (the report says so)
            return new(FileTextStatus.Unreadable, null);
        }
    }

    // ── Normalising: upper case, one kind of dash, no line breaks inside a number, single spaces ──────────────

    static readonly Regex Dashes = new("[‐‑‒–—―−﹘﹣－]", RegexOptions.Compiled);
    static readonly Regex DashBreak = new(@"-[ \t]*\r?\n[ \t]*", RegexOptions.Compiled);
    static readonly Regex Space = new(@"\s+", RegexOptions.Compiled);

    public static string Normalise(string s)
    {
        s = s.Replace(' ', ' ').Replace("­", "");     // no-break space; soft hyphen
        s = Dashes.Replace(s, "-");
        s = DashBreak.Replace(s, "-");                            // "SOP-\n001" (a PDF line break) → "SOP-001"
        s = Space.Replace(s, " ");
        return s.Trim().ToUpperInvariant();
    }

    static string Decode(byte[] b)
    {
        var s = Encoding.UTF8.GetString(b);
        return s.Contains('�') ? Encoding.Latin1.GetString(b) : s;
    }

    static void Check(Stopwatch clock, int chars)
    {
        if (clock.Elapsed > MaxTime) throw new TimeoutException();
        if (chars > MaxTextChars * 2) throw new InvalidDataException("text too long");
    }

    // ── PDF ───────────────────────────────────────────────────────────────────────────────────────────────────

    static string Pdf(byte[] content, Stopwatch clock)
    {
        using var reader = new PdfReader(new MemoryStream(content));
        using var pdf = new PdfDocument(reader);
        var sb = new StringBuilder();
        for (int i = 1; i <= pdf.GetNumberOfPages(); i++)
        {
            sb.Append(PdfTextExtractor.GetTextFromPage(pdf.GetPage(i))).Append('\n');
            Check(clock, sb.Length);
            if (sb.Length > MaxTextChars) break;
        }
        return sb.ToString();
    }

    // ── .docx .xlsx .pptx / .odt .ods .odp: text nodes of the content XML ────────────────────────────────────

    /// <summary>The XML parts holding the text: body, headers, footers, notes, comments, cells, slides.</summary>
    static bool TextPart(string ext, string name) => ext switch
    {
        ".docx" => name.StartsWith("word/") && name.EndsWith(".xml") && !name.Contains("/_rels/")
                   && !name.EndsWith("styles.xml") && !name.EndsWith("settings.xml") && !name.EndsWith("fontTable.xml")
                   && !name.EndsWith("webSettings.xml") && !name.Contains("theme/") && !name.EndsWith("numbering.xml"),
        ".xlsx" => name == "xl/sharedStrings.xml" || (name.StartsWith("xl/worksheets/") && name.EndsWith(".xml") && !name.Contains("/_rels/"))
                   || name.StartsWith("xl/comments"),
        ".pptx" => (name.StartsWith("ppt/slides/") || name.StartsWith("ppt/notesSlides/")) && name.EndsWith(".xml") && !name.Contains("/_rels/"),
        _ => name == "content.xml" || name == "styles.xml"      // OpenDocument: body + headers/footers
    };

    /// <summary>Elements that end a paragraph, cell or line: a space is put after them so words do not run together.
    /// Inline runs (w:r, text:span) are joined without a space, so a number split into runs stays whole.</summary>
    static readonly HashSet<string> Breaks = new()
    {
        "p", "tab", "br", "cr", "tc", "c", "si", "h", "line-break", "s", "table-cell", "list-item", "frame", "note", "txBody"
    };

    static string ZipXml(byte[] content, string ext, Stopwatch clock)
    {
        using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
        if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("too many entries");
        var parts = zip.Entries.Where(e => TextPart(ext, e.FullName)).OrderBy(e => e.FullName, StringComparer.Ordinal).ToList();
        long unpacked = 0;
        var sb = new StringBuilder();
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
        foreach (var e in parts)
        {
            unpacked += e.Length;
            if (unpacked > MaxUnpackedBytes) throw new InvalidDataException("archive too large when unpacked");
            using var s = new Budget(e.Open(), MaxUnpackedBytes - (unpacked - e.Length));   // the declared size may lie
            using var xr = XmlReader.Create(s, settings);
            int n = 0;
            while (xr.Read())
            {
                if (xr.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace)
                    sb.Append(xr.Value);
                else if ((xr.NodeType == XmlNodeType.EndElement || (xr.NodeType == XmlNodeType.Element && xr.IsEmptyElement))
                         && Breaks.Contains(xr.LocalName))
                    sb.Append(' ');
                if (++n % 2000 == 0) Check(clock, sb.Length);
            }
            sb.Append('\n');
            Check(clock, sb.Length);
            if (sb.Length > MaxTextChars) break;
        }
        return sb.ToString();
    }

    /// <summary>A read-only stream that stops after a byte budget (protects against archive bombs).</summary>
    sealed class Budget : Stream
    {
        readonly Stream _inner; long _left;
        public Budget(Stream inner, long budget) { _inner = inner; _left = Math.Max(0, budget); }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = _inner.Read(buffer, offset, count);
            _left -= n;
            if (_left < 0) throw new InvalidDataException("archive too large when unpacked");
            return n;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }
    }
}
