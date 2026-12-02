using Warehouse.Core;

var folder = Path.Combine(Path.GetTempPath(), "WarehouseChecks", Guid.NewGuid().ToString("N"));
var path = Path.Combine(folder, "warehouse.json");
try
{
    using (var store = new JsonWarehouseStore(path))
    {
        var service = new WarehouseService(store);
        Check("T01 — пустой склад", service.FindProducts("", false).Count == 0);
        service.AddProduct(" kb-01 ", "Коробка", "шт.", "А-01", 5);
        Check("T02 — новая карточка", Current(service).Sku == "KB-01" && Current(service).Stock == 0);
        Reject<ArgumentException>("T03 — повтор артикула", () =>
            service.AddProduct("kb-01", "Повтор", "шт.", "А-02", 0));
        service.RegisterMovement("KB-01", MovementKind.Receipt, 12, "Накладная 17");
        Check("T04 — приход 12", Current(service).Stock == 12 && service.GetJournal().Count == 1);
        service.RegisterMovement("KB-01", MovementKind.Issue, 8, "Заявка 04");
        Check("T05 — расход 8 и порог", Current(service).Stock == 4 &&
            service.FindProducts("", true).Count == 1 && service.GetJournal()[0].Balance == 4);
        Reject<InvalidOperationException>("T06 — расход сверх остатка", () =>
            service.RegisterMovement("KB-01", MovementKind.Issue, 5, ""));
        Check("T06 — состояние не изменилось", Current(service).Stock == 4 && service.GetJournal().Count == 2);
        Reject<ArgumentException>("T07 — нулевой приход", () =>
            service.RegisterMovement("KB-01", MovementKind.Receipt, 0, ""));
        service.EditProduct("KB-01", "Коробка большая", "Б-03", 4);
        Check("T08 — поиск, редактирование и равенство порогу",
            service.FindProducts("коробка", true).Count == 1 &&
            service.FindProducts("б-03", false).Count == 1 &&
            service.FindProducts("А-01", false).Count == 0 && Current(service).Stock == 4);
        Reject<IOException>("T09 — повторное открытие файла", () =>
        {
            using var other = new JsonWarehouseStore(path);
        });
    }
    using (var store = new JsonWarehouseStore(path))
    {
        var reopened = new WarehouseService(store);
        Check("T10 — повторный запуск", Current(reopened).Stock == 4 &&
            reopened.GetJournal().Count == 2 && File.Exists(path + ".bak"));
        reopened.RegisterMovement("KB-01", MovementKind.Issue, 4, "");
        Check("T11 — расход всего остатка", Current(reopened).Stock == 0);
    }
    File.WriteAllText(path, "{");
    using (var store = new JsonWarehouseStore(path))
    {
        Reject<InvalidDataException>("T12 — повреждённый JSON", () => _ = new WarehouseService(store));
        Check("T12 — исходный файл сохранён", File.ReadAllText(path) == "{");
    }

    var simulated = new FailingStore();
    var protectedService = new WarehouseService(simulated);
    protectedService.AddProduct("KB-01", "Коробка", "шт.", "А-01", 5);
    simulated.FailOnSave = true;
    Reject<IOException>("T13 — сбой записи", () =>
        protectedService.RegisterMovement("KB-01", MovementKind.Receipt, 3, ""));
    Check("T13 — нет частичного изменения", Current(protectedService).Stock == 0 &&
        protectedService.GetJournal().Count == 0 && simulated.Load().Movements.Length == 0);
    Console.WriteLine("Все 13 сценариев пройдены.");
}
finally
{
    if (Directory.Exists(folder))
        Directory.Delete(folder, recursive: true);
}

static Product Current(WarehouseService service) => service.FindProducts("", false).Single();

static void Check(string label, bool condition)
{
    if (!condition)
        throw new InvalidOperationException("Проверка не пройдена: " + label);
    Console.WriteLine("OK  " + label);
}

static void Reject<T>(string label, Action action) where T : Exception
{
    try { action(); }
    catch (T) { Console.WriteLine("OK  " + label); return; }
    throw new InvalidOperationException("Ожидался отказ: " + label);
}

sealed class FailingStore : IWarehouseStore
{
    private WarehouseState state = WarehouseState.Empty;

    public bool FailOnSave { get; set; }
    public WarehouseState Load() => state;

    public void Save(WarehouseState next)
    {
        if (FailOnSave)
            throw new IOException("Ошибка записи для проверочного сценария.");
        state = next;
    }
}