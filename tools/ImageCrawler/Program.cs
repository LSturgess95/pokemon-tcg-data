// Downloads the set logos and symbols in sets/v1/en and the card images in cards/v1/en that
// aren't in images/ yet:
//   images/sets/{setId}/{setId}_logo.{ext}
//   images/sets/{setId}/{setId}_symbol.{ext}
//   images/cards/{setId}/{cardId}/{cardId}_{size}.{ext}
//   images/cards/{setId}/{cardId}/{cardId}_{size}_{variant}.{ext}
//
// Usage (from the repo root):
//   dotnet run --project tools/ImageCrawler -c Release -- [--delay 1.5] [setId ...]
//
// - One request at a time, at least --delay seconds apart (default 1.5).
// - Images already on disk are skipped, so an interrupted run carries on where it
//   stopped. Delete an image to fetch it again.
// - The extension comes from the file itself: Scrydex serves both PNG and JPEG.
// - Where a variant uses the same URL as another image of the card, the file is copied
//   rather than downloaded twice.
// - Scrydex answers with a stand-in picture for images it doesn't have. Those are
//   logged and not saved.
// - Progress goes to the console and to tools/ImageCrawler/crawl.log.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Shared;

string[] sizes = ["small", "medium", "large"];
string[] extensions = [".png", ".jpg", ".webp", ".gif"];
const int MaxConsecutiveFailures = 20;

var delay = TimeSpan.FromSeconds(1.5);
var onlySets = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--delay" && i + 1 < args.Length && double.TryParse(args[++i], out var seconds) && seconds >= 0.2)
        delay = TimeSpan.FromSeconds(seconds);
    else if (args[i].StartsWith('-'))
    {
        Console.Error.WriteLine("Usage: dotnet run --project tools/ImageCrawler -c Release -- [--delay seconds (min 0.2)] [setId ...]");
        return 2;
    }
    else onlySets.Add(args[i]);
}

var root = FindRoot();
using var log = new StreamWriter(Path.Combine(root, "tools", "ImageCrawler", "crawl.log"), append: true) { AutoFlush = true };
void Log(string message)
{
    var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
    Console.WriteLine(line);
    log.WriteLine(line);
}

var sets = JsonFiles("sets")
    .Select(f => JsonNode.Parse(File.ReadAllText(f))!)
    .Select(s => (Id: (string)s["id"]!, Json: s))
    .ToList();
var cardFiles = JsonFiles("cards").ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => f);
var unknown = onlySets.Where(id => !cardFiles.ContainsKey(id) && sets.All(s => s.Id != id)).ToList();
if (unknown.Count > 0) { Console.Error.WriteLine($"Not in sets/v1/en or cards/v1/en: {string.Join(", ", unknown)}"); return 2; }
bool Wanted(string setId) => onlySets.Count == 0 || onlySets.Contains(setId);

// Every image that isn't on disk, in batches: the logos and symbols first, then one batch per set of cards.
var batches = new List<(string Name, List<Image> Images)>
{
    ("set logos and symbols", (from set in sets
        where Wanted(set.Id)
        from kind in new[] { "logo", "symbol" }
        let url = (string?)set.Json[kind]
        where url is not null
        select new Image(url, Path.Combine(root, "images", "sets", set.Id), $"{set.Id}_{kind}")).ToList()),
};
foreach (var (setId, file) in cardFiles.Where(f => Wanted(f.Key)).OrderBy(f => f.Key, StringComparer.Ordinal))
    batches.Add((setId, JsonNode.Parse(File.ReadAllText(file))!.AsArray().SelectMany(c => CardImages(setId, c!)).ToList()));

var total = batches.Sum(b => b.Images.Count);
var onDisk = new Dictionary<string, Dictionary<string, string>>(); // folder -> file name without extension -> path
batches = batches.Select(b => (b.Name, b.Images.Where(i => Existing(i) is null).ToList())).Where(b => b.Item2.Count > 0).ToList();
var toFetch = batches.Sum(b => b.Images.Count);
var requests = batches.Sum(b => b.Images.Select(i => i.Url).Distinct().Count());
Log($"Starting: {total:N0} images, {total - toFetch:N0} already saved, {toFetch:N0} to fetch " +
    $"(~{requests:N0} requests, {delay.TotalSeconds:0.##}s apart, about {Hours(requests * delay)}).");
if (toFetch == 0) return 0;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); Log("Ctrl+C: stopping after the current request."); };

var http = new ThrottledClient(delay, Log);
var standIns = new HashSet<string>();
int saved = 0, copied = 0, notSaved = 0, consecutiveFailures = 0;
long bytes = 0;
var stopped = false;
var timer = Stopwatch.StartNew();
try
{
    // Learn what the stand-in pictures look like by asking for a card and a set that don't exist.
    foreach (var name in sizes.Select(s => "no-such-set-0/" + s).Concat(["no-such-set-logo/logo", "no-such-set-symbol/symbol"]))
        if (await http.GetBytesAsync("https://images.scrydex.com/pokemon/" + name, cts.Token) is { } standIn)
            standIns.Add(Hash(standIn));

    foreach (var (batch, n) in batches.Select((b, i) => (b, i + 1)))
    {
        var (savedBefore, copiedBefore, notSavedBefore, batchTimer) = (saved, copied, notSaved, Stopwatch.StartNew());
        foreach (var image in batch.Images)
        {
            cts.Token.ThrowIfCancellationRequested();
            if (image.SameAs is { } original && Existing(original) is { } source)
            {
                Save(image, File.ReadAllBytes(source), Path.GetExtension(source));
                copied++;
                continue;
            }

            var data = await http.GetBytesAsync(image.Url, cts.Token);
            var extension = data is null ? null : Extension(data);
            if (data is not null && extension is not null && !standIns.Contains(Hash(data)))
            {
                Save(image, data, extension);
                saved++;
                bytes += data.Length;
                consecutiveFailures = 0;
                continue;
            }

            notSaved++;
            if (data is not null && extension is not null)
            {
                Log($"  {image.Name}: Scrydex has no image, only its stand-in picture ({image.Url}).");
                consecutiveFailures = 0;
                continue;
            }
            Log($"  {image.Name}: {(data is null ? "not found (404)" : "the response isn't an image")} ({image.Url}).");
            if (++consecutiveFailures >= MaxConsecutiveFailures)
                throw new StopCrawlException($"{MaxConsecutiveFailures} images in a row failed; requests may be being challenged.");
        }
        Log($"[{n}/{batches.Count}] {batch.Name}: {saved - savedBefore} downloaded, {copied - copiedBefore} copied, " +
            $"{notSaved - notSavedBefore} not available, {batchTimer.Elapsed:h\\:mm\\:ss}.");
    }
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
    stopped = true;
    Log("Stopped by Ctrl+C.");
}
catch (StopCrawlException e)
{
    stopped = true;
    Log($"STOPPED: {e.Message}");
}

Log($"Finished in {Hours(timer.Elapsed)}: {saved:N0} downloaded ({bytes / 1e6:N0} MB), {copied:N0} copied, {notSaved:N0} not available, {http.Requests:N0} requests.");
return stopped || notSaved > 0 ? 1 : 0;

string[] JsonFiles(string kind) => Directory.GetFiles(Path.Combine(root, kind, "v1", "en"), "*.json");

IEnumerable<Image> CardImages(string setId, JsonNode card)
{
    var cardId = ((string)card["id"]!).Replace("?", "question"); // Windows doesn't allow "?" in names
    var folder = Path.Combine(root, "images", "cards", setId, cardId);
    var byUrl = new Dictionary<string, Image>();
    var sources = new[] { (Suffix: "", Images: card["images"]) }
        .Concat((card["variants"]?.AsArray() ?? []).Select(v => (Suffix: "_" + (string)v!["name"]!, Images: v["images"])));
    foreach (var (suffix, images) in sources)
        foreach (var image in images?.AsArray() ?? [])
            foreach (var size in sizes)
            {
                if ((string?)image![size] is not { } url) continue;
                var result = new Image(url, folder, $"{cardId}_{size}{suffix}", byUrl.GetValueOrDefault(url));
                byUrl.TryAdd(url, result);
                yield return result;
            }
}

string? Existing(Image image)
{
    if (!onDisk.TryGetValue(image.Folder, out var files))
    {
        files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(image.Folder))
            foreach (var path in Directory.EnumerateFiles(image.Folder))
                if (extensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
                    files[Path.GetFileNameWithoutExtension(path)] = path;
        onDisk[image.Folder] = files;
    }
    return files.GetValueOrDefault(image.Name);
}

void Save(Image image, byte[] data, string extension)
{
    Directory.CreateDirectory(image.Folder);
    var path = Path.Combine(image.Folder, image.Name + extension);
    File.WriteAllBytes(path + ".tmp", data); // so an interrupted write never looks like a finished image
    File.Move(path + ".tmp", path, overwrite: true);
    onDisk[image.Folder][image.Name] = path;
}

static string? Extension(ReadOnlySpan<byte> data) =>
    data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? ".png"
    : data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ".jpg"
    : data.StartsWith("GIF8"u8) ? ".gif"
    : data.Length > 12 && data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8) ? ".webp"
    : null;

static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

static string Hours(TimeSpan time) => $"{(int)time.TotalHours}h {time.Minutes:00}m";

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (Directory.Exists(Path.Combine(dir.FullName, "sets")) && Directory.Exists(Path.Combine(dir.FullName, "cards")))
            return dir.FullName;
    throw new InvalidOperationException("Run this from inside the pokemon-tcg-data repo.");
}

/// <param name="Name">File name without its extension.</param>
/// <param name="SameAs">An earlier image of the same card with the same URL.</param>
sealed record Image(string Url, string Folder, string Name, Image? SameAs = null);
