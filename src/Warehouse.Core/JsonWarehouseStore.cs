using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace Warehouse.Core;

public sealed class JsonWarehouseStore : IWarehouseStore, IDisposable
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic)
    };

    private readonly string path;
    private readonly FileStream lockFile;

    public JsonWarehouseStore(string path)
    {
        this.path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
        lockFile = new FileStream(this.path + ".lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    public WarehouseState Load()
    {
        try
        {
            using var input = File.OpenRead(path);
            return JsonSerializer.Deserialize<WarehouseState>(input, Options)
                ?? throw new InvalidDataException("Файл склада пуст.");
        }
        catch (FileNotFoundException)
        {
            return WarehouseState.Empty;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Файл склада повреждён.", ex);
        }
    }

    public void Save(WarehouseState state)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(output, state, Options);
                output.Flush(flushToDisk: true);
            }
            if (File.Exists(path))
                File.Replace(temporary, path, path + ".bak");
            else
                File.Move(temporary, path);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { /* Временный файл не влияет на данные склада. */ }
            catch (UnauthorizedAccessException) { /* Исходную ошибку записи сохраняем. */ }
        }
    }

    public void Dispose() => lockFile.Dispose();
}