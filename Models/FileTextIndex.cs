using System.ComponentModel.DataAnnotations;

namespace OpenQMS.Models
{
    /// <summary>Whether a file's text could be read for the document-mentions search (1.7.0).</summary>
    public enum FileTextStatus
    {
        Indexed     = 0,   // text read and stored
        NoText      = 1,   // a readable format with no text in it (e.g. a scanned PDF)
        Unsupported = 2,   // a format MintQMS does not read (images, old Office formats, archives)
        TooLarge    = 3,   // over the size limit
        Unreadable  = 4,   // damaged, password-protected, or reading took too long
        Missing     = 5    // the stored file was not found
    }

    /// <summary>
    /// The text of one stored file — a controlled-document version or an attachment of any module — read once in the
    /// background, so that "Where is this document mentioned?" can search every file quickly (1.7.0). Information only:
    /// files that cannot be read are kept with the reason, so the report can say what it did not search.
    /// </summary>
    public class FileTextIndex
    {
        public int Id { get; set; }

        /// <summary>The file table, e.g. "AppDocument", "DeviationAttachment".</summary>
        [Required, StringLength(64)]
        public string Source { get; set; } = string.Empty;

        /// <summary>The row id in that table.</summary>
        public int SourceId { get; set; }

        [StringLength(255)]
        public string FileName { get; set; } = string.Empty;

        public FileTextStatus Status { get; set; }

        /// <summary>The file's text, normalised for searching (upper case, dashes unified, spaces collapsed).</summary>
        public string? Text { get; set; }

        public DateTime IndexedOn { get; set; }
    }
}
