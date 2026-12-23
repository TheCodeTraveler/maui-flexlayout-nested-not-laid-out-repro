namespace NestedFlexRepro;

public partial class XamlRow : FlexLayout
{
	public XamlRow() => InitializeComponent();

	public FlexLayout Overlay => OverlayLayout;

	public BoxView Badge => BadgeView;
}
