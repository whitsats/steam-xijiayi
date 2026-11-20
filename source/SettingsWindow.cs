using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

internal class SettingsWindow : Window
{
	private static readonly int[] Intervals = new int[5] { 1, 2, 6, 12, 24 };

	private readonly AppConfig _cfg;

	private readonly TextBox _cookieBox;

	private readonly TextBox _proxyBox;

	private readonly CheckBox _autoStart;

	private readonly List<Button> _chips = new List<Button>();

	private Border _veil;

	private int _intervalIdx = 2;

	public bool Saved;

	public SettingsWindow(AppConfig cfg)
	{
		_cfg = cfg;
		for (int i = 0; i < Intervals.Length; i++)
		{
			if (Intervals[i] == cfg.IntervalHours)
			{
				_intervalIdx = i;
			}
		}
		base.Title = "设置";
		base.Width = 470.0;
		base.Height = 600.0;
		base.MinWidth = (base.MaxWidth = base.Width);
		base.MinHeight = (base.MaxHeight = base.Height);
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.WindowStyle = WindowStyle.None;
		base.Background = Brushes.Transparent;
		base.FontFamily = new FontFamily("Microsoft YaHei UI");
		base.Foreground = Ui.ColorBrush("#F1F5F9");
		try
		{
			base.Icon = Application.Current.MainWindow.Icon;
		}
		catch
		{
		}
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 44.0,
			ResizeBorderThickness = new Thickness(4.0),
			GlassFrameThickness = new Thickness(-1.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		Grid grid = new Grid
		{
			RowDefinitions =
			{
				new RowDefinition
				{
					Height = new GridLength(44.0)
				},
				new RowDefinition
				{
					Height = new GridLength(1.0, GridUnitType.Star)
				}
			}
		};
		Grid grid2 = new Grid();
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(16.0, 0.0, 0.0, 0.0)
		};
		FrameworkElement frameworkElement = Ui.GiftGlyph(20.0);
		frameworkElement.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		stackPanel.Children.Add(frameworkElement);
		stackPanel.Children.Add(Ui.MakeLabel("设置", 12.0, Color.FromRgb(203, 213, 225), bold: true));
		grid2.Children.Add(stackPanel);
		Button button = Ui.MakeCaptionButton("✕");
		button.Click += delegate
		{
			Close();
		};
		button.HorizontalAlignment = HorizontalAlignment.Right;
		button.VerticalAlignment = VerticalAlignment.Center;
		button.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		WindowChrome.SetIsHitTestVisibleInChrome(button, hitTestVisible: true);
		grid2.Children.Add(button);
		Grid.SetRow(grid2, 0);
		grid.Children.Add(grid2);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(18.0, 6.0, 18.0, 16.0)
		};
		Border border = MakeCard();
		StackPanel stackPanel3 = (StackPanel)border.Child;
		stackPanel3.Children.Add(CardTitle("Steam 登录", "账号登录后自动刷新登录状态；密码不会保存。下方可保留旧版手动凭证作为备用。"));
		Button qrLogin = Ui.MakeButton("Steam 账号登录", Ui.Grad("#F43F5E", "#E11D48"), Ui.Grad("#FB7185", "#F43F5E"), Ui.Grad("#E11D48", "#BE123C"), Ui.ColorBrush("#FFFFFF"), double.NaN, 34.0, 10.0, 12.0);
		qrLogin.Margin = new Thickness(0, 8, 0, 0);
		qrLogin.Click += delegate { SteamAuth.PasswordLogin(this, _proxyBox.Text.Trim(), ok => { if (ok) { _cookieBox.Clear(); _cfg.Cookie = ""; _cfg.Save(); System.Windows.MessageBox.Show(this, "Steam 登录已保存，之后将自动刷新。", "登录成功"); } }); };
		stackPanel3.Children.Add(qrLogin);
		_cookieBox = DarkBox(58.0, wrap: true);
		_cookieBox.Text = SteamAuth.HasRefreshToken() ? "" : cfg.Cookie;
		_cookieBox.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		stackPanel3.Children.Add(_cookieBox);
		Button epicLogin = Ui.MakeButton("Epic 授权登录", Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"), Ui.ColorBrush("#E2E8F0"), double.NaN, 34.0, 10.0, 12.0);
		epicLogin.Margin = new Thickness(0, 8, 0, 0);
		epicLogin.Click += delegate { EpicClient.Login(this, _proxyBox.Text.Trim()); };
		stackPanel3.Children.Add(epicLogin);
		stackPanel2.Children.Add(border);
		Border border2 = MakeCard();
		border2.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		StackPanel stackPanel4 = (StackPanel)border2.Child;
		stackPanel4.Children.Add(Row(CardCaption("检查间隔"), BuildChips()));
		_autoStart = MakeToggle();
		Grid grid3 = Row(CardCaption("开机自启"), _autoStart);
		grid3.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);
		stackPanel4.Children.Add(grid3);
		stackPanel2.Children.Add(border2);
		Border border3 = MakeCard();
		border3.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		StackPanel stackPanel5 = (StackPanel)border3.Child;
		stackPanel5.Children.Add(CardTitle("网络代理（可选）", "留空 = 直连；直连不通时填代理软件的地址，如 http://127.0.0.1:7890"));
		_proxyBox = DarkBox(32.0, wrap: false);
		_proxyBox.Text = cfg.Proxy;
		_proxyBox.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		stackPanel5.Children.Add(_proxyBox);
		stackPanel2.Children.Add(border3);
		Grid grid4 = new Grid
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0)
		};
		grid4.ColumnDefinitions.Add(new ColumnDefinition());
		grid4.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(12.0)
		});
		grid4.ColumnDefinitions.Add(new ColumnDefinition());
		Button button2 = Ui.MakeButton("保存", Ui.Grad("#F43F5E", "#E11D48"), Ui.Grad("#FB7185", "#F43F5E"), Ui.Grad("#E11D48", "#BE123C"), Ui.ColorBrush("#FFFFFF"), double.NaN, 42.0, 13.0, 13.0);
		button2.Click += delegate
		{
			SaveAndClose();
		};
		Grid.SetColumn(button2, 0);
		grid4.Children.Add(button2);
		Button button3 = Ui.MakeButton("取消", Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"), Ui.ColorBrush("#E2E8F0"), double.NaN, 42.0, 13.0, 13.0);
		button3.Click += delegate
		{
			Close();
		};
		Grid.SetColumn(button3, 2);
		grid4.Children.Add(button3);
		stackPanel2.Children.Add(grid4);
		Grid.SetRow(stackPanel2, 1);
		grid.Children.Add(stackPanel2);
		_veil = new Border
		{
			Background = MakeVeil()
		};
		_veil.Child = grid;
		base.Content = _veil;
		base.SourceInitialized += delegate
		{
			Glass.Apply(this, _veil);
		};
	}

	private void SaveAndClose()
	{
		_cfg.Cookie = _cookieBox.Text.Trim();
		_cfg.Proxy = _proxyBox.Text.Trim();
		_cfg.IntervalHours = Intervals[_intervalIdx];
		_cfg.Save();
		try
		{
			Autostart.Set(_autoStart.IsChecked == true);
		}
		catch
		{
		}
		Saved = true;
		Close();
	}

	private Border MakeCard()
	{
		Border border = new Border();
		border.Background = new SolidColorBrush(Color.FromArgb(13, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		border.CornerRadius = new CornerRadius(14.0);
		border.Padding = new Thickness(14.0, 12.0, 14.0, 14.0);
		Border border2 = border;
		border2.Child = new StackPanel();
		return border2;
	}

	private UIElement CardTitle(string title, string desc)
	{
		StackPanel stackPanel = new StackPanel();
		TextBlock textBlock = Ui.MakeLabel(title, 11.5, Color.FromRgb(226, 232, 240), bold: true);
		textBlock.HorizontalAlignment = HorizontalAlignment.Left;
		stackPanel.Children.Add(textBlock);
		TextBlock textBlock2 = Ui.MakeLabel(desc, 9.5, Color.FromRgb(138, 152, 173), bold: false);
		textBlock2.HorizontalAlignment = HorizontalAlignment.Left;
		textBlock2.TextAlignment = TextAlignment.Left;
		textBlock2.TextWrapping = TextWrapping.Wrap;
		textBlock2.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock2);
		return stackPanel;
	}

	private TextBlock CardCaption(string text)
	{
		TextBlock textBlock = Ui.MakeLabel(text, 11.5, Color.FromRgb(203, 213, 225), bold: true);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		return textBlock;
	}

	private Grid Row(FrameworkElement left, FrameworkElement right)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		Grid.SetColumn(left, 0);
		grid.Children.Add(left);
		right.HorizontalAlignment = HorizontalAlignment.Right;
		right.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(right, 1);
		grid.Children.Add(right);
		return grid;
	}

	private FrameworkElement BuildChips()
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Orientation = Orientation.Horizontal;
		StackPanel stackPanel2 = stackPanel;
		for (int i = 0; i < Intervals.Length; i++)
		{
			int idx = i;
			Button button = Ui.MakeButton("", Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"), Ui.ColorBrush("#CBD5E1"), double.NaN, 30.0, 15.0, 11.0);
			button.Content = new TextBlock
			{
				Text = Intervals[i] + " 小时",
				Margin = new Thickness(12.0, 0.0, 12.0, 0.0)
			};
			button.Click += delegate
			{
				_intervalIdx = idx;
				RefreshChips();
			};
			_chips.Add(button);
			stackPanel2.Children.Add(button);
		}
		RefreshChips();
		return stackPanel2;
	}

	private void RefreshChips()
	{
		for (int i = 0; i < _chips.Count; i++)
		{
			bool flag = i == _intervalIdx;
			_chips[i].Background = (flag ? Ui.Grad("#F43F5E", "#E11D48") : Ui.GhostBrush("#334155"));
			_chips[i].Foreground = (flag ? Ui.ColorBrush("#FFFFFF") : Ui.ColorBrush("#94A3B8"));
		}
	}

	private CheckBox MakeToggle()
	{
		CheckBox checkBox = new CheckBox();
		checkBox.IsChecked = Autostart.Enabled();
		checkBox.Cursor = Cursors.Hand;
		checkBox.FocusVisualStyle = null;
		CheckBox checkBox2 = checkBox;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(CheckBox));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Grid));
		frameworkElementFactory.SetValue(FrameworkElement.WidthProperty, 46.0);
		frameworkElementFactory.SetValue(FrameworkElement.HeightProperty, 26.0);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(Border), "track");
		frameworkElementFactory2.SetValue(Border.CornerRadiusProperty, new CornerRadius(13.0));
		frameworkElementFactory2.SetValue(Border.BackgroundProperty, Ui.GhostBrush("#475569"));
		FrameworkElementFactory frameworkElementFactory3 = new FrameworkElementFactory(typeof(Border), "knob");
		frameworkElementFactory3.SetValue(FrameworkElement.WidthProperty, 20.0);
		frameworkElementFactory3.SetValue(FrameworkElement.HeightProperty, 20.0);
		frameworkElementFactory3.SetValue(Border.CornerRadiusProperty, new CornerRadius(10.0));
		frameworkElementFactory3.SetValue(Border.BackgroundProperty, new SolidColorBrush(Config.FromHex("#CBD5E1")));
		frameworkElementFactory3.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
		frameworkElementFactory3.SetValue(FrameworkElement.MarginProperty, new Thickness(3.0, 3.0, 3.0, 3.0));
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		frameworkElementFactory.AppendChild(frameworkElementFactory3);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger();
		trigger.Property = ToggleButton.IsCheckedProperty;
		trigger.Value = true;
		Trigger trigger2 = trigger;
		trigger2.Setters.Add(new Setter(Border.BackgroundProperty, Ui.Grad("#F43F5E", "#E11D48"), "track"));
		trigger2.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(23.0, 3.0, 3.0, 3.0), "knob"));
		trigger2.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.White, "knob"));
		controlTemplate.Triggers.Add(trigger2);
		checkBox2.Template = controlTemplate;
		return checkBox2;
	}

	private TextBox DarkBox(double height, bool wrap)
	{
		TextBox textBox = new TextBox();
		textBox.Height = height;
		textBox.Background = new SolidColorBrush(Color.FromRgb(13, 22, 42));
		textBox.Foreground = Ui.ColorBrush("#E2E8F0");
		textBox.BorderBrush = Ui.GhostBrush("#475569");
		textBox.BorderThickness = new Thickness(1.0);
		textBox.CaretBrush = Brushes.White;
		textBox.Padding = new Thickness(10.0, 6.0, 10.0, 6.0);
		textBox.FontSize = 10.5;
		textBox.TextWrapping = ((!wrap) ? TextWrapping.NoWrap : TextWrapping.Wrap);
		textBox.AcceptsReturn = false;
		textBox.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
		textBox.VerticalContentAlignment = VerticalAlignment.Center;
		TextBox textBox2 = textBox;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(TextBox));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "bd");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
		FrameworkElementFactory child = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
		frameworkElementFactory.AppendChild(child);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger();
		trigger.Property = UIElement.IsKeyboardFocusWithinProperty;
		trigger.Value = true;
		Trigger trigger2 = trigger;
		trigger2.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(176, 244, 63, 94)), "bd"));
		controlTemplate.Triggers.Add(trigger2);
		textBox2.Template = controlTemplate;
		return textBox2;
	}

	private Brush MakeVeil()
	{
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush();
		linearGradientBrush.StartPoint = new Point(0.0, 0.0);
		linearGradientBrush.EndPoint = new Point(0.0, 1.0);
		linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(153, 10, 16, 28), 0.0));
		linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(140, 22, 34, 58), 1.0));
		return linearGradientBrush;
	}
}
