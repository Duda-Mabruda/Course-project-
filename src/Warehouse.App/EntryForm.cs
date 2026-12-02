using System.Globalization;
using Warehouse.Core;

namespace Warehouse.App;

public sealed class EntryForm : Form
{
    private readonly TableLayoutPanel fields = new()
    {
        Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2
    };
    private readonly Label error = new()
    {
        Dock = DockStyle.Fill, ForeColor = Color.Firebrick, TextAlign = ContentAlignment.MiddleLeft,
        AccessibleName = "Ошибка ввода"
    };

    private EntryForm(string title, int height)
    {
        Text = title;
        ClientSize = new Size(530, height);
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 153));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(fields);
    }

    public static EntryForm ForProduct(Product? p, Action<string, string, string, string, int> save)
    {
        var form = new EntryForm(p is null ? "Добавление товара" : "Редактирование товара", 304);
        var sku = form.AddField("Артикул", TextInput(p?.Sku, 24, p is not null));
        var name = form.AddField("Наименование", TextInput(p?.Name, 80));
        var unit = form.AddField("Ед. измерения", TextInput(p?.Unit ?? "шт.", 12, p is not null));
        var location = form.AddField("Ячейка", TextInput(p?.Location, 30));
        var min = form.AddField("Минимум", TextInput((p?.Minimum ?? 0).ToString(CultureInfo.InvariantCulture), 12));
        form.SetActions("Сохранить", () => save(sku.Text, name.Text, unit.Text, location.Text, ReadQuantity(min.Text, 0, "Минимум")));
        return form;
    }

    public static EntryForm ForMovement(Product p, MovementKind kind, Action<int, string> save)
    {
        var name = kind == MovementKind.Receipt ? "Приход" : "Расход";
        var form = new EntryForm(name + " товара", 268);
        form.AddField("Товар", TextInput($"{p.Sku} — {p.Name}", 110, true));
        form.AddField("Текущий остаток", TextInput($"{p.Stock} {p.Unit}", 30, true));
        var quantity = form.AddField("Количество", TextInput("1", 12));
        var note = form.AddField("Примечание", TextInput(null, 100));
        form.SetActions("Провести", () => save(ReadQuantity(quantity.Text, 1, "Количество"), note.Text));
        return form;
    }

    private T AddField<T>(string label, T control) where T : Control
    {
        var row = fields.RowCount++;
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        fields.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        control.AccessibleName = label;
        fields.Controls.Add(control, 1, row);
        return control;
    }

    private void SetActions(string buttonText, Action save)
    {
        fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        fields.Controls.Add(error, 0, fields.RowCount++);
        fields.SetColumnSpan(error, 2);
        var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, AutoSize = true };
        var accept = new Button { Text = buttonText, AutoSize = true };
        accept.Click += (_, _) =>
        {
            try
            {
                save();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                error.Text = ex.Message;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error.Text = "Запись не выполнена. Проверьте доступ к файлу склада.";
            }
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange([cancel, accept]);
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        fields.Controls.Add(buttons, 0, fields.RowCount++);
        fields.SetColumnSpan(buttons, 2);
        AcceptButton = accept;
        CancelButton = cancel;
    }

    private static TextBox TextInput(string? value, int max, bool readOnly = false) =>
        new() { Text = value ?? "", MaxLength = max, ReadOnly = readOnly, TabStop = !readOnly };

    private static int ReadQuantity(string value, int minimum, string label)
    {
        if (!int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var quantity)
            || quantity < minimum || quantity > WarehouseService.MaxQuantity)
            throw new ArgumentException($"«{label}» — целое число от {minimum} до 999 999 999.");
        return quantity;
    }
}