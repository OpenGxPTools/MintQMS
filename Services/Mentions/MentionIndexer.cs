using Microsoft.EntityFrameworkCore;
using OpenQMS.Data;
using OpenQMS.Models;

namespace OpenQMS.Services.Mentions;

/// <summary>One stored file to read: its table, row id, name, and either its content (held in the database) or its
/// path under wwwroot (held on disk).</summary>
public sealed class FileRow
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string? Path { get; set; }
    public byte[]? Content { get; set; }
}

/// <summary>A table of stored files: every row id, and the rows for some ids.</summary>
public sealed record FileSource(string Key,
                                Func<ApplicationDbContext, IQueryable<int>> Ids,
                                Func<ApplicationDbContext, List<int>, IQueryable<FileRow>> Rows);

/// <summary>
/// Reads the text of every stored file once — controlled-document versions and the attachments of every module — and
/// keeps it in <see cref="FileTextIndex"/> for the document-mentions search (1.7.0). Runs in the background
/// (<see cref="MentionIndexWorker"/>); the report also runs a short pass first so a file just uploaded is included.
/// Stored files never change after upload (they are hash-checked), so a file is read only once. Deleted files keep
/// their row but are left out by the search (the attachment tables' global filter, AppDocument.IsDeleted).
/// </summary>
public class MentionIndexer
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<MentionIndexer> _log;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public MentionIndexer(ApplicationDbContext db, IWebHostEnvironment env, ILogger<MentionIndexer> log)
    {
        _db = db; _env = env; _log = log;
    }

    /// <summary>Every table of stored files.</summary>
    public static readonly IReadOnlyList<FileSource> Sources = new List<FileSource>
    {
        new("AppDocument", db => db.AppDocument.Where(d => !d.IsDeleted && d.Content != null).Select(d => d.Id),
            (db, ids) => db.AppDocument.Where(d => ids.Contains(d.Id)).Select(d => new FileRow { Id = d.Id, FileName = d.Title + d.FileExtension, Content = d.Content })),
        new("TrainingAttachment", db => db.TrainingAttachment.Select(a => a.Id),
            (db, ids) => db.TrainingAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Content = a.Content })),
        new("DeviationAttachment", db => db.DeviationAttachment.Select(a => a.Id),
            (db, ids) => db.DeviationAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("CapaAttachment", db => db.CapaAttachment.Select(a => a.Id),
            (db, ids) => db.CapaAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("ChangeAttachment", db => db.ChangeAttachment.Select(a => a.Id),
            (db, ids) => db.ChangeAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("ComplaintAttachment", db => db.ComplaintAttachment.Select(a => a.Id),
            (db, ids) => db.ComplaintAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("AuditAttachment", db => db.AuditAttachment.Select(a => a.Id),
            (db, ids) => db.AuditAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("RiskAttachment", db => db.RiskAttachment.Select(a => a.Id),
            (db, ids) => db.RiskAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("MaintenanceAttachment", db => db.MaintenanceAttachment.Select(a => a.Id),
            (db, ids) => db.MaintenanceAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("SupplierDocument", db => db.SupplierDocument.Select(a => a.Id),
            (db, ids) => db.SupplierDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("SupplierSnapshotDocument", db => db.SupplierSnapshotDocument.Select(a => a.Id),
            (db, ids) => db.SupplierSnapshotDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("ProductDocument", db => db.ProductDocument.Select(a => a.Id),
            (db, ids) => db.ProductDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("MaterialDocument", db => db.MaterialDocument.Select(a => a.Id),
            (db, ids) => db.MaterialDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("ProcessDocument", db => db.ProcessDocument.Select(a => a.Id),
            (db, ids) => db.ProcessDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("AssetDocument", db => db.AssetDocument.Select(a => a.Id),
            (db, ids) => db.AssetDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("CustomerDocument", db => db.CustomerDocument.Select(a => a.Id),
            (db, ids) => db.CustomerDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("ServiceDocument", db => db.ServiceDocument.Select(a => a.Id),
            (db, ids) => db.ServiceDocument.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("ReleaseDocument", db => db.ReleaseDocuments.Select(a => a.Id),
            (db, ids) => db.ReleaseDocuments.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("AEAttachment", db => db.AEAttachment.Select(a => a.Id),
            (db, ids) => db.AEAttachment.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("PSURAttachment", db => db.PSURAttachments.Select(a => a.Id),
            (db, ids) => db.PSURAttachments.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("RIDocument", db => db.RIDocuments.Select(a => a.Id),
            (db, ids) => db.RIDocuments.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.FilePath })),
        new("LCDocument", db => db.LCDocuments.Select(a => a.Id),
            (db, ids) => db.LCDocuments.Where(a => ids.Contains(a.Id)).Select(a => new FileRow { Id = a.Id, FileName = a.FileName, Path = a.StoragePath })),
    };

    public sealed record Progress(int Total, int Pending)
    {
        public int Done => Total - Pending;
        public bool Complete => Pending == 0;
    }

    /// <summary>Files known and files not yet read.</summary>
    public async Task<Progress> ProgressAsync()
    {
        int total = 0, pending = 0;
        foreach (var s in Sources)
        {
            var ids = await s.Ids(_db).ToListAsync();
            var done = (await _db.FileTextIndex.Where(f => f.Source == s.Key).Select(f => f.SourceId).ToListAsync()).ToHashSet();
            total += ids.Count;
            pending += ids.Count(id => !done.Contains(id));
        }
        return new Progress(total, pending);
    }

    /// <summary>Reads files not yet read, oldest tables first, until <paramref name="budget"/> has passed or
    /// <paramref name="maxFiles"/> were read. Returns the number read. One pass at a time.</summary>
    public async Task<int> RunPassAsync(TimeSpan budget, int maxFiles = int.MaxValue, CancellationToken ct = default)
    {
        if (!await Gate.WaitAsync(budget, ct)) return 0;
        try
        {
            var until = DateTime.UtcNow + budget;
            int read = 0;
            // a stored file not found (e.g. storage briefly unavailable) is looked for again after an hour
            var retryBefore = DateTime.UtcNow.AddHours(-1);
            var stale = await _db.FileTextIndex.Where(f => f.Status == FileTextStatus.Missing && f.IndexedOn < retryBefore).Take(500).ToListAsync(ct);
            if (stale.Count > 0) { _db.FileTextIndex.RemoveRange(stale); await _db.SaveChangesAsync(ct); _db.ChangeTracker.Clear(); }
            foreach (var s in Sources)
            {
                var done = (await _db.FileTextIndex.Where(f => f.Source == s.Key).Select(f => f.SourceId).ToListAsync(ct)).ToHashSet();
                var pending = (await s.Ids(_db).ToListAsync(ct)).Where(id => !done.Contains(id)).OrderBy(id => id).ToList();
                foreach (var batch in pending.Chunk(20))
                {
                    foreach (var row in await s.Rows(_db, batch.ToList()).AsNoTracking().ToListAsync(ct))
                    {
                        if (DateTime.UtcNow > until || read >= maxFiles || ct.IsCancellationRequested) return read;
                        _db.FileTextIndex.Add(Read(s.Key, row));
                        await _db.SaveChangesAsync(ct);
                        _db.ChangeTracker.Clear();
                        read++;
                    }
                }
            }
            return read;
        }
        finally { Gate.Release(); }
    }

    FileTextIndex Read(string source, FileRow row)
    {
        var entry = new FileTextIndex { Source = source, SourceId = row.Id, FileName = Trim(row.FileName), IndexedOn = DateTime.UtcNow };
        try
        {
            byte[]? content = row.Content;
            if (content == null && !string.IsNullOrEmpty(row.Path))
            {
                if (!TextExtractor.Reads(Path.GetExtension(row.FileName))) { entry.Status = FileTextStatus.Unsupported; return entry; }
                var full = Locate(row.Path);
                if (full != null)
                {
                    if (new FileInfo(full).Length > TextExtractor.MaxFileBytes) { entry.Status = FileTextStatus.TooLarge; return entry; }
                    content = File.ReadAllBytes(full);
                }
            }
            var r = TextExtractor.Extract(content, row.FileName);
            entry.Status = r.Status;
            entry.Text = r.Text;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Document mentions: could not read {Source} #{Id}", source, row.Id);
            entry.Status = FileTextStatus.Unreadable;
        }
        return entry;
    }

    /// <summary>The stored file on disk: where the download actions read it (wwwroot under the working directory), else
    /// under the web root; never outside either. Null when not found.</summary>
    string? Locate(string relative)
    {
        var roots = new[] { Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"), _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot") };
        foreach (var r in roots.Select(Path.GetFullPath).Distinct())
        {
            var full = Path.GetFullPath(Path.Combine(r, relative.TrimStart('/', '\\')));
            if (full.StartsWith(r + Path.DirectorySeparatorChar) && File.Exists(full)) return full;
        }
        return null;
    }

    static string Trim(string s) => s.Length <= 255 ? s : s[..255];

    /// <summary>The text of one file, from the index or read now (and stored) when not read yet — used by the check
    /// of a new document version's references at submission and approval.</summary>
    public async Task<FileTextIndex?> TextOfAsync(string source, int id)
    {
        var hit = await _db.FileTextIndex.AsNoTracking().FirstOrDefaultAsync(f => f.Source == source && f.SourceId == id);
        if (hit != null) return hit;
        var s = Sources.First(x => x.Key == source);
        var row = await s.Rows(_db, new List<int> { id }).AsNoTracking().FirstOrDefaultAsync();
        if (row == null) return null;
        var entry = Read(source, row);
        await Gate.WaitAsync();
        try
        {
            if (!await _db.FileTextIndex.AnyAsync(f => f.Source == source && f.SourceId == id))
            {
                _db.FileTextIndex.Add(entry);
                await _db.SaveChangesAsync();
                _db.ChangeTracker.Clear();
            }
        }
        finally { Gate.Release(); }
        return entry;
    }
}

/// <summary>Reads new and not-yet-read files in the background (document-mentions search, 1.7.0): shortly after
/// start-up — the first start of 1.7.0 reads every existing file, one at a time — and then every minute.</summary>
public class MentionIndexWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<MentionIndexWorker> _log;
    private readonly TimeSpan _interval;

    public MentionIndexWorker(IServiceScopeFactory scopes, ILogger<MentionIndexWorker> log, IConfiguration config)
    {
        _scopes = scopes; _log = log;
        _interval = TimeSpan.FromSeconds(Math.Clamp(config.GetValue("DocumentMentions:IntervalSeconds", 60), 5, 3600));
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(15), stop); } catch (OperationCanceledException) { return; }
        while (!stop.IsCancellationRequested)
        {
            try
            {
                int read;
                do
                {
                    using var scope = _scopes.CreateScope();
                    read = await scope.ServiceProvider.GetRequiredService<MentionIndexer>().RunPassAsync(TimeSpan.FromSeconds(30), 200, stop);
                    if (read > 0) await Task.Delay(TimeSpan.FromSeconds(1), stop);     // low priority: let requests through
                } while (read > 0 && !stop.IsCancellationRequested);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                // An unhandled exception in a BackgroundService stops the whole host; log and try again later.
                _log.LogError(ex, "Document mentions: background reading failed");
            }
            try { await Task.Delay(_interval, stop); } catch (OperationCanceledException) { return; }
        }
    }
}
