using Warehouse.Core;

namespace Warehouse.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WarehouseCoursework", "warehouse.json");
        try
        {
            using var store = new JsonWarehouseStore(path);
            Application.Run(new MainForm(new WarehouseService(store)));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Не удалось открыть хранилище склада.\n{ex.Message}\n\n{path}",
                "Складской учёт", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}