namespace NestedFlexRepro;

public partial class XamlRow : FlexLayout
{
	public XamlRow() => InitializeComponent();

	public FlexLayout NestedLayout => Nested;

	public BoxView NestedBadge => Badge;
}
