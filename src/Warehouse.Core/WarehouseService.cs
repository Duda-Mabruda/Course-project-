namespace Warehouse.Core;

public sealed class WarehouseService
{
    public const int MaxQuantity = 999_999_999;

    private readonly IWarehouseStore store;
    private WarehouseState state;

    public WarehouseService(IWarehouseStore store)
    {
        this.store = store;
        state = store.Load();
        ValidateState(state);
    }

    public IReadOnlyList<Product> FindProducts(string query, bool lowOnly)
    {
        query = query.Trim();
        return state.Products
            .Where(p => !lowOnly || p.Stock <= p.Minimum)
            .Where(p => Matches(p.Sku, query) || Matches(p.Name, query) || Matches(p.Location, query))
            .OrderBy(p => p.Sku, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public IReadOnlyList<Movement> GetJournal() => state.Movements.Reverse().ToArray();

    public void AddProduct(string sku, string name, string unit, string location, int minimum)
    {
        var product = ReadProduct(sku, name, unit, location, minimum);
        if (state.Products.Any(p => MatchesSku(p.Sku, product.Sku)))
            throw new ArgumentException("Товар с таким артикулом уже существует.");
        Commit(state with { Products = [.. state.Products, product] });
    }

    public void EditProduct(string sku, string name, string location, int minimum)
    {
        var old = FindProduct(sku);
        var product = ReadProduct(old.Sku, name, old.Unit, location, minimum);
        Commit(state with { Products = ReplaceProduct(product with { Stock = old.Stock }) });
    }

    public void RegisterMovement(string sku, MovementKind kind, int quantity, string note)
    {
        var old = FindProduct(sku);
        if (quantity is < 1 or > MaxQuantity)
            throw new ArgumentException("Количество должно быть целым и больше нуля.");
        if (!Enum.IsDefined(kind))
            throw new ArgumentException("Неизвестный вид операции.");
        if (kind == MovementKind.Issue && quantity > old.Stock)
            throw new InvalidOperationException("На складе недостаточно товара для расхода.");
        var balance = kind == MovementKind.Receipt ? old.Stock + quantity : old.Stock - quantity;
        if (balance > MaxQuantity)
            throw new InvalidOperationException("Остаток превысит 999 999 999.");
        note = note.Trim();
        if (note.Length > 100)
            throw new ArgumentException("Примечание должно содержать не более 100 символов.");

        var movement = new Movement(DateTimeOffset.UtcNow, old.Sku, kind, quantity, balance, note);
        Commit(state with
        {
            Products = ReplaceProduct(old with { Stock = balance }),
            Movements = [.. state.Movements, movement]
        });
    }

    private void Commit(WarehouseState next)
    {
        store.Save(next);
        state = next;
    }

    private Product FindProduct(string sku) =>
        state.Products.FirstOrDefault(p => MatchesSku(p.Sku, sku))
        ?? throw new ArgumentException("Товар не найден.");

    private Product[] ReplaceProduct(Product product) => state.Products.Select(
        p => MatchesSku(p.Sku, product.Sku) ? product : p).ToArray();

    private static bool MatchesSku(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(string text, string query) =>
        text.Contains(query, StringComparison.CurrentCultureIgnoreCase);

    private static Product ReadProduct(string sku, string name, string unit, string location, int minimum)
    {
        sku = Required(sku, 24, "Артикул").ToUpperInvariant();
        name = Required(name, 80, "Наименование");
        unit = Required(unit, 12, "Единица измерения");
        location = Required(location, 30, "Ячейка");
        if (minimum is < 0 or > MaxQuantity)
            throw new ArgumentException("Минимальный остаток вне допустимого диапазона.");
        return new Product(sku, name, unit, location, minimum);
    }

    private static string Required(string value, int max, string label)
    {
        value = value?.Trim() ?? "";
        if (value.Length == 0 || value.Length > max)
            throw new ArgumentException($"Поле «{label}» должно содержать от 1 до {max} символов.");
        return value;
    }

    private static void ValidateState(WarehouseState snapshot)
    {
        if (snapshot.Version != 1 || snapshot.Products is null || snapshot.Movements is null)
            throw new InvalidDataException("Неподдерживаемый формат файла склада.");

        var balances = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var product in snapshot.Products)
        {
            if (product is null)
                throw new InvalidDataException("Обнаружена пустая карточка товара.");
            Product normalized;
            try
            {
                normalized = ReadProduct(
                    product.Sku, product.Name, product.Unit, product.Location, product.Minimum);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException("Некорректная карточка товара.", ex);
            }
            if (normalized != product with { Stock = 0 } ||
                !balances.TryAdd(product.Sku, 0))
                throw new InvalidDataException("Нарушена структура справочника товаров.");
        }

        foreach (var movement in snapshot.Movements)
        {
            if (movement is null || string.IsNullOrEmpty(movement.Sku) ||
                !balances.TryGetValue(movement.Sku, out var previous) ||
                !Enum.IsDefined(movement.Kind) || movement.Quantity is < 1 or > MaxQuantity ||
                movement.Note is null || movement.Note.Length > 100 || movement.Time == default)
                throw new InvalidDataException("Некорректная запись журнала.");
            var next = movement.Kind == MovementKind.Receipt
                ? previous + movement.Quantity : previous - movement.Quantity;
            if (next is < 0 or > MaxQuantity || next != movement.Balance)
                throw new InvalidDataException("Нарушена последовательность остатков в журнале.");
            balances[movement.Sku] = next;
        }

        if (snapshot.Products.Any(p => p.Stock != balances[p.Sku]))
            throw new InvalidDataException("Остатки товаров не совпадают с журналом.");
    }
}