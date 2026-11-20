using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

internal static class Ui
{
	public static Brush ColorBrush(string hex)
	{
		return new SolidColorBrush(Config.FromHex(hex));
	}

	public static Brush GhostBrush(string hex)
	{
		Color color = Config.FromHex(hex);
		color.A = 102;
		return new SolidColorBrush(color);
	}

	public static Brush Grad(string a, string b)
	{
		return new LinearGradientBrush(Config.FromHex(a), Config.FromHex(b), 90.0);
	}

	public static TextBlock MakeLabel(string text, double size, Color color, bool bold)
	{
		TextBlock textBlock = new TextBlock();
		textBlock.Text = text;
		textBlock.FontSize = size;
		textBlock.Foreground = new SolidColorBrush(color);
		textBlock.FontWeight = (bold ? FontWeights.Bold : FontWeights.Normal);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		return textBlock;
	}

	public static Button MakeButton(string text, Brush bg, Brush hover, Brush pressed, Brush fg, double width, double height, double radius, double fontSize)
	{
		Button button = new Button();
		button.Content = text;
		button.Width = width;
		button.Height = height;
		button.Cursor = Cursors.Hand;
		button.FontSize = fontSize;
		button.FontWeight = FontWeights.Bold;
		button.Foreground = fg;
		button.Background = bg;
		button.BorderThickness = new Thickness(0.0);
		button.FocusVisualStyle = null;
		Button button2 = button;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(Button));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "bd");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Border.BackgroundProperty));
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		frameworkElementFactory2.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		frameworkElementFactory2.SetValue(TextBlock.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger();
		trigger.Property = UIElement.IsMouseOverProperty;
		trigger.Value = true;
		Trigger trigger2 = trigger;
		trigger2.Setters.Add(new Setter(Border.BackgroundProperty, hover, "bd"));
		Trigger trigger3 = new Trigger();
		trigger3.Property = ButtonBase.IsPressedProperty;
		trigger3.Value = true;
		Trigger trigger4 = trigger3;
		trigger4.Setters.Add(new Setter(Border.BackgroundProperty, pressed, "bd"));
		Trigger trigger5 = new Trigger();
		trigger5.Property = UIElement.IsEnabledProperty;
		trigger5.Value = false;
		Trigger trigger6 = trigger5;
		trigger6.Setters.Add(new Setter(Border.BackgroundProperty, GhostBrush("#334155"), "bd"));
		trigger6.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromArgb(85, 226, 232, 240))));
		controlTemplate.Triggers.Add(trigger2);
		controlTemplate.Triggers.Add(trigger4);
		controlTemplate.Triggers.Add(trigger6);
		button2.Template = controlTemplate;
		return button2;
	}

	public static Button MakeCaptionButton(string glyph)
	{
		return MakeButton(glyph, new SolidColorBrush(Colors.Transparent), new SolidColorBrush(Color.FromArgb(51, byte.MaxValue, byte.MaxValue, byte.MaxValue)), new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue)), ColorBrush("#94A3B8"), 32.0, 26.0, 6.0, 10.0);
	}

	public static FrameworkElement GiftGlyph(double size)
	{
		if (Application.Current != null && Application.Current.MainWindow != null && Application.Current.MainWindow.Icon != null)
			return new Image { Width = size, Height = size, Source = Application.Current.MainWindow.Icon };
		Canvas canvas = new Canvas();
		canvas.Width = 24.0;
		canvas.Height = 24.0;
		Canvas canvas2 = canvas;
		canvas2.Children.Add(GlyphPath("M4,8 L20,8 A1,1 0 0 1 21,9 L21,11 A1,1 0 0 1 20,12 L4,12 A1,1 0 0 1 3,11 L3,9 A1,1 0 0 1 4,8 Z"));
		canvas2.Children.Add(GlyphPath("M12,8 L12,21"));
		canvas2.Children.Add(GlyphPath("M19,12 L19,19 A2,2 0 0 1 17,21 L7,21 A2,2 0 0 1 5,19 L5,12"));
		canvas2.Children.Add(GlyphPath("M7.5,8 A2.5,2.5 0 0 1 7.5,3 A4.8,8 0 0 1 12,8 A4.8,8 0 0 1 16.5,3 A2.5,2.5 0 0 1 16.5,8"));
		Border border = new Border();
		border.Width = size;
		border.Height = size;
		border.CornerRadius = new CornerRadius(size * 0.33);
		border.Background = new LinearGradientBrush(Config.AccentA, Config.AccentB, 45.0);
		border.Child = new Viewbox
		{
			Child = canvas2,
			Margin = new Thickness(1.0)
		};
		return border;
	}

	private static Path GlyphPath(string data)
	{
		Path path = new Path();
		path.Data = Geometry.Parse(data);
		path.Stroke = Brushes.White;
		path.StrokeThickness = 2.0;
		path.StrokeLineJoin = PenLineJoin.Round;
		path.StrokeStartLineCap = PenLineCap.Round;
		path.StrokeEndLineCap = PenLineCap.Round;
		return path;
	}
}
