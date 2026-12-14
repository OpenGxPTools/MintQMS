using OpenQMS.Models;

namespace OpenQMS.Services.Mentions;

/// <summary>The fixed English texts of the document-mentions screens (translated through the usual resources), shared by
/// the report, its Excel export and the note in the Obsolete window so they always say the same.</summary>
public static class MentionTexts
{
    public const string Disclaimer =
        "About this list: it is produced automatically by searching the text of documents and attachments for the document number. " +
        "It may be incomplete: scanned files, images, old or unreadable file formats, and documents that mention this one in other " +
        "words (for example by title only) are not covered. It is provided for information only. It is not a GMP control and gives " +
        "no guarantee that every mention has been found.";

    public const string BeforeObsolete =
        "Before you continue: this document is mentioned in the documents, records and attachments listed below. Check whether making " +
        "it obsolete affects any of them from a GMP point of view. Where it might, tell the people responsible for those records, or " +
        "ask them for information or actions, before or after you proceed as appropriate.";

    public const string NoAccess = "No access: ask {0}";
    public const string NoAccessQualityManagers = "No access: ask a Quality Manager ({0})";
    public const string NoAccessNobody = "No access: ask a Quality Manager";

    /// <summary>The "who to ask" line of a record the person may not open (English key; the views translate it).</summary>
    public static (string Key, string? Arg) NoAccessText(MentionRow r) =>
        string.IsNullOrWhiteSpace(r.Contact) ? (NoAccessNobody, null)
        : r.ContactIsQualityManagers ? (NoAccessQualityManagers, r.Contact) : (NoAccess, r.Contact);

    public static string Section(MentionSection s) => s switch
    {
        MentionSection.Documents => "Controlled documents",
        MentionSection.Attachments => "Attachments in other records",
        _ => "Master-data links"
    };

    public static string Kind(MentionKind k) => k switch
    {
        MentionKind.Document => "Controlled document",
        MentionKind.InUse => "In use: check whether an update is needed",
        _ => "Records an event: usually information only"
    };

    public static string Reason(FileTextStatus s) => s switch
    {
        FileTextStatus.NoText => "No text (e.g. a scanned file)",
        FileTextStatus.Unsupported => "File type not searched (image, old Office format or archive)",
        FileTextStatus.TooLarge => "File too large",
        FileTextStatus.Missing => "Stored file not found",
        _ => "Could not be read (damaged, password-protected or too slow)"
    };
}
