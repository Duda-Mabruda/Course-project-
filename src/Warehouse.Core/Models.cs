namespace Warehouse.Core;

public enum MovementKind { Receipt, Issue }

public sealed record Product(
    string Sku, string Name, string Unit, string Location, int Minimum, int Stock = 0);

public sealed record Movement(
    DateTimeOffset Time, string Sku, MovementKind Kind,
    int Quantity, int Balance, string Note);

public sealed record WarehouseState(int Version, Product[] Products, Movement[] Movements)
{
    public static WarehouseState Empty => new(1, [], []);
}

public interface IWarehouseStore
{
    WarehouseState Load();
    void Save(WarehouseState state);
}