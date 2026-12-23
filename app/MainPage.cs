using Microsoft.Maui.Layouts;

namespace NestedFlexRepro;

// Every pair of rows shows the same content twice: directly in a nested FlexLayout, and in a FlexLayout inside a Grid.
// The Grid row is the control, and it is also the workaround.
public class MainPage : ContentPage
{
	readonly VerticalStackLayout page = new() { Padding = new Thickness(20, 40, 20, 0), Spacing = 3 };
	readonly List<(string Name, View Nested, View Content)> rows = [];
	readonly List<(string Name, Button Button)> buttons = [];
	readonly List<Action> laterChanges = [];

	public MainPage()
	{
		BackgroundColor = Colors.White;

		AddTextThatChanges();
		AddTagThatArrivesLater();
		AddSizedFirstChild();
		AddAbsoluteFromCode();
		AddAbsoluteFromXaml();
		AddButton();

		Content = page;
		Loaded += async (_, _) => await ChangeAndReport();
	}

	async Task ChangeAndReport()
	{
		await Task.Delay(TimeSpan.FromSeconds(2));
		foreach (var change in laterChanges)
			change();

		await Task.Delay(TimeSpan.FromSeconds(2));
		foreach (var (name, button) in buttons)
			Tap.MiddleOf(button, name);

		await Task.Delay(TimeSpan.FromSeconds(1));
		Report();
	}

	void AddTextThatChanges()
	{
		AddGrowingRow("text", CreateContent("#FF00FF", out var label), label);
		AddGrowingRow("text-grid", InGrid(CreateContent("#00FF00", out var controlLabel)), controlLabel);

		FlexLayout CreateContent(string color, out Label label)
		{
			var created = new Label { Text = "Loading", TextColor = Colors.Black, BackgroundColor = Color.FromArgb(color) };
			laterChanges.Add(() => created.Text = "Here is the text from the server");
			label = created;
			return new FlexLayout { Children = { created } };
		}
	}

	void AddTagThatArrivesLater()
	{
		AddGrowingRow("tag", CreateContent("#FF8000", out var tag), tag);
		AddGrowingRow("tag-grid", InGrid(CreateContent("#00FFFF", out var controlTag)), controlTag);

		FlexLayout CreateContent(string color, out BoxView tag)
		{
			var created = CreateBadge(color);
			var tags = new FlexLayout { Children = { CreateBadge("#C0C0C0") } };
			laterChanges.Add(() => tags.Children.Add(created));
			tag = created;
			return tags;
		}
	}

	void AddSizedFirstChild()
	{
		var badge = CreateBadge("#FF0000");
		var nested = new FlexLayout { Children = { badge } };
		SetSize(nested, 40);
		AddRow("first", CreateRow(nested, CreateBox()), nested, badge);

		var controlBadge = CreateBadge("#0000FF");
		var grid = new Grid { Children = { new FlexLayout { Children = { controlBadge } } } };
		SetSize(grid, 40);
		AddRow("first-grid", CreateRow(grid, CreateBox()), grid, controlBadge);
	}

	void AddAbsoluteFromCode()
	{
		var badge = CreateBadge("#8000FF");
		var overlay = new FlexLayout { Children = { badge } };
		var row = CreateRow(CreateBox(), overlay);
		overlay.Position = FlexPosition.Absolute;
		AddRow("absolute-code", row, overlay, badge);
	}

	void AddAbsoluteFromXaml()
	{
		var row = new XamlRow();
		AddRow("absolute-xaml", row, row.Overlay, row.Badge);

		var controlBadge = CreateBadge("#008080");
		var overlay = new FlexLayout { Children = { controlBadge } };
		AddRow("absolute-grid", new Grid { Children = { CreateRow(CreateBox()), overlay } }, overlay, controlBadge);
	}

	void AddButton()
	{
		var button = CreateButton("button");
		AddSizedRow("button", new FlexLayout { BackgroundColor = Color.FromArgb("#FFC0CB"), Children = { button } }, button);

		var controlButton = CreateButton("button-grid");
		AddSizedRow("button-grid", new Grid { BackgroundColor = Color.FromArgb("#90EE90"), Children = { new FlexLayout { Children = { controlButton } } } }, controlButton);

		void AddSizedRow(string name, View nested, Button button)
		{
			SetSize(nested, 120);
			AddRow(name, CreateRow(CreateBox(), nested), nested, button);
		}

		Button CreateButton(string name)
		{
			var button = new Button { Text = "Tap", WidthRequest = 80, HeightRequest = 40, Padding = 0, CornerRadius = 0 };
			button.Clicked += (_, _) => Console.WriteLine($"REPRO CLICKED {name}");
			buttons.Add((name, button));
			return button;
		}
	}

	static Grid InGrid(FlexLayout layout) => new() { Children = { layout } };

	static BoxView CreateBadge(string color) => new() { Color = Color.FromArgb(color), WidthRequest = 40, HeightRequest = 40 };

	static BoxView CreateBox() => new() { Color = Color.FromArgb("#606060"), WidthRequest = 60, HeightRequest = 40 };

	static void SetSize(View view, double width)
	{
		view.WidthRequest = width;
		view.HeightRequest = 40;
		view.HorizontalOptions = LayoutOptions.Start;
		view.VerticalOptions = LayoutOptions.Start;
	}

	static FlexLayout CreateRow(params View[] children)
	{
		var row = new FlexLayout { HeightRequest = 40, BackgroundColor = Color.FromArgb("#E0E0E0") };
		foreach (var child in children)
			row.Children.Add(child);

		return row;
	}

	void AddGrowingRow(string name, View nested, View content)
	{
		FlexLayout.SetGrow(nested, 1);
		AddRow(name, CreateRow(CreateBox(), nested), nested, content);
	}

	void AddRow(string name, View row, View nested, View content)
	{
		page.Children.Add(new Label { Text = name, FontSize = 11, TextColor = Colors.Black });
		page.Children.Add(row);
		rows.Add((name, nested, content));
	}

	void Report()
	{
		var version = typeof(FlexLayout).Assembly.GetCustomAttributes(false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion;
		Console.WriteLine($"REPRO VERSION {version}");

		foreach (var (name, nested, content) in rows)
			Console.WriteLine($"REPRO ROW {name} nestedFrame={Describe(nested.Frame)} contentFrame={Describe(content.Frame)} contentDesiredWidth={FormattableString.Invariant($"{content.DesiredSize.Width:0.#}")}");

		Console.WriteLine("REPRO DONE");
	}

	static string Describe(Rect rect) => FormattableString.Invariant($"({rect.X:0.#},{rect.Y:0.#},{rect.Width:0.#}x{rect.Height:0.#})");
}
