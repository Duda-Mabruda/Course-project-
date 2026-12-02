using Warehouse.Core;

namespace Warehouse.App;

public sealed class MainForm : Form
{
    private readonly WarehouseService service;
    private readonly DataGridView products = CreateGrid();
    private readonly DataGridView journal = CreateGrid();
    private readonly TextBox query = new() { Width = 245, PlaceholderText = "Артикул, товар или ячейка" };
    private readonly CheckBox lowOnly = new() { Text = "Только к пополнению", AutoSize = true };
    private readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly Button edit = MakeButton("Изменить");
    private readonly Button receipt = MakeButton("Приход");
    private readonly Button issue = MakeButton("Расход");

    public MainForm(WarehouseService service)
    {
        this.service = service;
        Text = "Складской учёт";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(950, 510);
        ClientSize = new Size(1010, 500);
        Font = new Font("Segoe UI", 10);
        BackColor = Color.White;

        AddColumns(products, ("Артикул", 90), ("Наименование", 220), ("Ед.", 60),
            ("Ячейка", 95), ("Остаток", 80), ("Минимум", 80), ("Состояние", 125));
        AddColumns(journal, ("Дата и время", 140), ("Операция", 90), ("Артикул", 90),
            ("Кол-во", 75), ("Остаток после", 115), ("Примечание", 240));

        var add = MakeButton("Добавить товар");
        add.Click += (_, _) => OpenProduct(null);
        edit.Click += (_, _) => { if (SelectedProduct is { } p) OpenProduct(p); };
        receipt.Click += (_, _) => OpenMovement(MovementKind.Receipt);
        issue.Click += (_, _) => OpenMovement(MovementKind.Issue);
        query.AccessibleName = "Поиск товара";
        query.TextChanged += (_, _) => RefreshProducts();
        lowOnly.CheckedChanged += (_, _) => RefreshProducts();
        products.SelectionChanged += (_, _) => UpdateActions();

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(4, 6, 4, 0)
        };
        query.Margin = new Padding(8, 7, 8, 3);
        lowOnly.Margin = new Padding(5, 8, 5, 3);
        toolbar.Controls.AddRange([add, edit, receipt, issue, query, lowOnly]);
        var catalog = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        catalog.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        catalog.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        catalog.Controls.Add(toolbar, 0, 0);
        catalog.Controls.Add(products, 0, 1);

        var goodsPage = new TabPage("Товары") { BackColor = Color.White, Padding = new Padding(4) };
        goodsPage.Controls.Add(catalog);
        var journalPage = new TabPage("Журнал движений") { BackColor = Color.White, Padding = new Padding(6) };
        journalPage.Controls.Add(journal);
        tabs.TabPages.AddRange([goodsPage, journalPage]);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 8),
            ColumnCount = 1, RowCount = 3
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.Controls.Add(new Label
        {
            Text = "Складской учёт", Font = new Font("Segoe UI", 18, FontStyle.Bold),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.Controls.Add(tabs, 0, 1);
        layout.Controls.Add(status, 0, 2);
        Controls.Add(layout);
        RefreshViews();
    }

    private Product? SelectedProduct => products.CurrentRow?.Tag as Product;

    private void OpenProduct(Product? existing)
    {
        using var dialog = EntryForm.ForProduct(existing, (sku, name, unit, location, min) =>
        {
            if (existing is null)
                service.AddProduct(sku, name, unit, location, min);
            else
                service.EditProduct(existing.Sku, name, location, min);
        });
        if (dialog.ShowDialog(this) == DialogResult.OK)
            RefreshViews();
    }

    private void OpenMovement(MovementKind kind)
    {
        if (SelectedProduct is not { } product)
            return;
        using var dialog = EntryForm.ForMovement(product, kind,
            (quantity, note) => service.RegisterMovement(product.Sku, kind, quantity, note));
        if (dialog.ShowDialog(this) == DialogResult.OK)
            RefreshViews();
    }

    private void RefreshViews()
    {
        RefreshProducts();
        journal.Rows.Clear();
        foreach (var movement in service.GetJournal())
        {
            journal.Rows.Add(movement.Time.LocalDateTime.ToString("dd.MM.yyyy HH:mm"),
                movement.Kind == MovementKind.Receipt ? "Приход" : "Расход",
                movement.Sku, movement.Quantity, movement.Balance, movement.Note);
        }
    }

    private void RefreshProducts()
    {
        var selected = SelectedProduct?.Sku;
        products.Rows.Clear();
        var found = service.FindProducts(query.Text, lowOnly.Checked);
        foreach (var p in found)
        {
            var needsStock = p.Stock <= p.Minimum;
            var index = products.Rows.Add(p.Sku, p.Name, p.Unit, p.Location, p.Stock, p.Minimum,
                needsStock ? "К пополнению" : "В норме");
            var row = products.Rows[index];
            row.Tag = p;
            if (needsStock)
                row.Cells[6].Style.BackColor = Color.FromArgb(255, 236, 193);
            if (p.Sku == selected)
                products.CurrentCell = row.Cells[0];
        }
        status.Text = $"Показано товаров: {found.Count}   |   К пополнению в списке: {found.Count(p => p.Stock <= p.Minimum)}";
        UpdateActions();
    }

    private void UpdateActions() => edit.Enabled = receipt.Enabled = issue.Enabled = SelectedProduct is not null;

    private static Button MakeButton(string text) =>
        new() { Text = text, AutoSize = true, Height = 33, Padding = new Padding(5, 0, 5, 0) };

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill, BackgroundColor = Color.White, ReadOnly = true,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
        RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        ColumnHeadersHeight = 34, RowTemplate = { Height = 30 },
        BorderStyle = BorderStyle.FixedSingle,
        AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.AliceBlue }
    };

    private static void AddColumns(DataGridView grid, params (string Text, float Weight)[] columns)
    {
        foreach (var (text, weight) in columns)
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = text, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable
            });
    }
}