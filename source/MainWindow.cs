using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;

internal class MainWindow : Window
{
	private readonly AppConfig _cfg = AppConfig.Load();

	private readonly ClaimStore _store = new ClaimStore();

	private bool _checking;

	private bool _quit;

	private bool _hideTipShown;

	private DateTime? _lastCheck;

	private DateTime? _nextCheck;

	private int _loginState;

	private TextBlock _loginChip;

	private TextBlock _intervalLabel;

	private System.Windows.Controls.Button _btnCheck;

	private System.Windows.Controls.Button _btnSettings;

	private TextBlock _stClaimed;

	private TextBlock _stLast;

	private TextBlock _stNext;

	private StackPanel _logPanel;

	private ScrollViewer _logScroll;

	private Border _veil;

	private NotifyIcon _tray;

	private System.Windows.Controls.MenuItem _miCheck;

	private System.Windows.Controls.MenuItem _miAutoStart;

	private System.Windows.Controls.ContextMenu _trayMenu;

	private Window _menuHost;

	private Icon _appIcon;

	public MainWindow()
	{
		base.Title = "喜加一助手";
		base.Width = 460.0;
		base.Height = 640.0;
		base.MinWidth = (base.MaxWidth = base.Width);
		base.MinHeight = (base.MaxHeight = base.Height);
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.WindowStyle = WindowStyle.None;
		base.Background = System.Windows.Media.Brushes.Transparent;
		base.FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI");
		base.Foreground = Ui.ColorBrush("#F1F5F9");
		base.Icon = GetAppIconSource();
		_store.Load();
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 44.0,
			ResizeBorderThickness = new Thickness(4.0),
			GlassFrameThickness = new Thickness(-1.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		BuildLayout();
		InitTray();
		EventHandler value = delegate
		{
			OnSourceInit();
		};
		base.SourceInitialized += value;
		base.Closing += OnClosing;
		base.Loaded += delegate
		{
			StartBackground();
		};
	}

	private void BuildLayout()
	{
		Grid grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(44.0)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		UIElement element = BuildTitleBar();
		Grid.SetRow(element, 0);
		grid.Children.Add(element);
		_loginChip = Ui.MakeLabel("● 正在初始化…", 10.5, System.Windows.Media.Color.FromRgb(148, 163, 184), bold: false);
		_loginChip.Margin = new Thickness(0.0, 2.0, 0.0, 6.0);
		Grid.SetRow(_loginChip, 1);
		grid.Children.Add(_loginChip);
		UIElement element2 = BuildStatsBar();
		Grid.SetRow(element2, 2);
		grid.Children.Add(element2);
		_btnCheck = Ui.MakeButton("立即检查", Ui.Grad("#F43F5E", "#E11D48"), Ui.Grad("#FB7185", "#F43F5E"), Ui.Grad("#E11D48", "#BE123C"), Ui.ColorBrush("#FFFFFF"), double.NaN, 46.0, 14.0, 13.5);
		_btnCheck.Margin = new Thickness(24.0, 8.0, 24.0, 12.0);
		_btnCheck.Click += delegate
		{
			ForceCheck();
		};
		Grid.SetRow(_btnCheck, 3);
		grid.Children.Add(_btnCheck);
		Border border = new Border();
		border.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(13, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		border.CornerRadius = new CornerRadius(14.0);
		border.Margin = new Thickness(24.0, 0.0, 24.0, 12.0);
		border.Padding = new Thickness(14.0, 10.0, 14.0, 10.0);
		Border border2 = border;
		_logScroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
		};
		_logPanel = new StackPanel();
		_logScroll.Content = _logPanel;
		border2.Child = _logScroll;
		Grid.SetRow(border2, 4);
		grid.Children.Add(border2);
		Grid grid2 = new Grid();
		grid2.Margin = new Thickness(24.0, 0.0, 24.0, 18.0);
		Grid grid3 = grid2;
		_btnSettings = Ui.MakeButton("设置", Ui.GhostBrush("#334155"), Ui.GhostBrush("#475569"), Ui.GhostBrush("#1E293B"), Ui.ColorBrush("#E2E8F0"), 110.0, 38.0, 12.0, 12.5);
		_btnSettings.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
		_btnSettings.Click += delegate
		{
			OpenSettings();
		};
		grid3.Children.Add(_btnSettings);
		_intervalLabel = Ui.MakeLabel("", 10.5, System.Windows.Media.Color.FromRgb(148, 163, 184), bold: false);
		_intervalLabel.VerticalAlignment = VerticalAlignment.Center;
		grid3.Children.Add(_intervalLabel);
		Grid.SetRow(grid3, 5);
		grid.Children.Add(grid3);
		_veil = new Border
		{
			Background = MakeVeil()
		};
		_veil.Child = grid;
		base.Content = _veil;
		AddLog("喜加一助手已启动，等待首次检查…");
		UpdateStats();
		UpdateStatusLabels();
	}

	private UIElement BuildTitleBar()
	{
		Grid grid = new Grid();
		StackPanel stackPanel = new StackPanel();
		stackPanel.Orientation = System.Windows.Controls.Orientation.Horizontal;
		stackPanel.VerticalAlignment = VerticalAlignment.Center;
		stackPanel.Margin = new Thickness(16.0, 0.0, 0.0, 0.0);
		StackPanel stackPanel2 = stackPanel;
		FrameworkElement frameworkElement = Ui.GiftGlyph(22.0);
		frameworkElement.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		stackPanel2.Children.Add(frameworkElement);
		stackPanel2.Children.Add(Ui.MakeLabel("喜加一助手", 12.0, System.Windows.Media.Color.FromRgb(203, 213, 225), bold: true));
		grid.Children.Add(stackPanel2);
		StackPanel stackPanel3 = new StackPanel();
		stackPanel3.Orientation = System.Windows.Controls.Orientation.Horizontal;
		stackPanel3.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
		stackPanel3.VerticalAlignment = VerticalAlignment.Center;
		stackPanel3.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		StackPanel stackPanel4 = stackPanel3;
		System.Windows.Controls.Button button = Ui.MakeCaptionButton("─");
		button.Click += delegate
		{
			HideToTray();
		};
		System.Windows.Controls.Button button2 = Ui.MakeCaptionButton("✕");
		button2.Click += delegate
		{
			HideToTray();
		};
		WindowChrome.SetIsHitTestVisibleInChrome(button, hitTestVisible: true);
		WindowChrome.SetIsHitTestVisibleInChrome(button2, hitTestVisible: true);
		stackPanel4.Children.Add(button);
		stackPanel4.Children.Add(button2);
		grid.Children.Add(stackPanel4);
		return grid;
	}

	private UIElement BuildStatsBar()
	{
		Border border = new Border();
		border.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(13, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		border.CornerRadius = new CornerRadius(14.0);
		border.Margin = new Thickness(24.0, 0.0, 24.0, 4.0);
		border.Padding = new Thickness(8.0, 12.0, 8.0, 13.0);
		Border border2 = border;
		Grid grid = new Grid();
		for (int i = 0; i < 5; i++)
		{
			grid.ColumnDefinitions.Add(new ColumnDefinition());
		}
		_stClaimed = MakeStatValue(grid, 0, "累计领取");
		_stLast = MakeStatValue(grid, 2, "上次检查");
		_stNext = MakeStatValue(grid, 4, "下次检查");
		AddVLine(grid, 1);
		AddVLine(grid, 3);
		border2.Child = grid;
		return border2;
	}

	private TextBlock MakeStatValue(Grid grid, int col, string caption)
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
		StackPanel stackPanel2 = stackPanel;
		TextBlock textBlock = new TextBlock();
		textBlock.Text = "—";
		textBlock.FontSize = 15.0;
		textBlock.FontWeight = FontWeights.Bold;
		textBlock.Foreground = Ui.ColorBrush("#F8FAFC");
		textBlock.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
		TextBlock textBlock2 = textBlock;
		TextBlock textBlock3 = Ui.MakeLabel(caption, 10.0, System.Windows.Media.Color.FromRgb(148, 163, 184), bold: false);
		textBlock3.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
		textBlock3.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		stackPanel2.Children.Add(textBlock2);
		stackPanel2.Children.Add(textBlock3);
		Grid.SetColumn(stackPanel2, col);
		grid.Children.Add(stackPanel2);
		return textBlock2;
	}

	private void AddVLine(Grid grid, int col)
	{
		System.Windows.Shapes.Rectangle rectangle = new System.Windows.Shapes.Rectangle();
		rectangle.Width = 1.0;
		rectangle.Height = 30.0;
		rectangle.Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(20, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		rectangle.VerticalAlignment = VerticalAlignment.Center;
		System.Windows.Shapes.Rectangle element = rectangle;
		Grid.SetColumn(element, col);
		grid.Children.Add(element);
	}

	private System.Windows.Media.Brush MakeVeil()
	{
		System.Windows.Media.LinearGradientBrush linearGradientBrush = new System.Windows.Media.LinearGradientBrush();
		linearGradientBrush.StartPoint = new System.Windows.Point(0.0, 0.0);
		linearGradientBrush.EndPoint = new System.Windows.Point(0.0, 1.0);
		linearGradientBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(153, 10, 16, 28), 0.0));
		linearGradientBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(140, 22, 34, 58), 1.0));
		return linearGradientBrush;
	}

	private void AddLog(string raw)
	{
		if (_logPanel != null)
		{
			System.Windows.Media.Brush foreground = Ui.ColorBrush("#94A3B8");
			string text = raw ?? "";
			if (text.Length > 0 && text[0] <= '\u0003')
			{
				char c = text[0];
				text = text.Substring(1);
				foreground = c switch
				{
					'\u0001' => Ui.ColorBrush("#34D399"),
					'\u0002' => Ui.ColorBrush("#FBBF24"),
					_ => Ui.ColorBrush("#F87171"),
				};
			}
			TextBlock textBlock = new TextBlock();
			textBlock.Text = $"{DateTime.Now:HH:mm:ss}  {text}";
			textBlock.FontSize = 10.5;
			textBlock.Foreground = foreground;
			textBlock.TextWrapping = TextWrapping.Wrap;
			textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 2.0);
			TextBlock element = textBlock;
			_logPanel.Children.Add(element);
			while (_logPanel.Children.Count > 150)
			{
				_logPanel.Children.Remove(_logPanel.Children[0]);
			}
			_logScroll.ScrollToEnd();
		}
	}

	private async void StartBackground()
	{
		await Task.Delay(1200);
		while (!_quit)
		{
			await RunCheckSafe(manual: false);
			if (_quit)
			{
				break;
			}
			_nextCheck = DateTime.Now.AddHours(_cfg.IntervalHours);
			UpdateStatusLabels();
			UpdateStats();
			UpdateTrayText();
			while (!_quit)
			{
				DateTime now = DateTime.Now;
				DateTime? nextCheck = _nextCheck;
				if (!(now < nextCheck))
				{
					break;
				}
				await Task.Delay(1000);
			}
		}
	}

	private async void ForceCheck()
	{
		if (_checking)
		{
			return;
		}
		_nextCheck = DateTime.Now.AddHours(_cfg.IntervalHours);
		try
		{
			await RunCheckSafe(manual: true);
		}
		catch (Exception ex)
		{
			Config.LogError("ForceCheck: " + ex);
		}
	}

	private async Task RunCheckSafe(bool manual)
	{
		if (_checking)
		{
			return;
		}
		_checking = true;
		SetCheckingUI(checking: true);
		try
		{
			int num = default(int);
			_ = num;
			_ = 0;
			try
			{
				await EpicClient.Check(_cfg.Proxy, new Progress<string>(AddLog));
				CheckResult res = await SteamClient.RunCheckAsync(_cfg, _store, new Progress<string>(AddLog));
				_lastCheck = DateTime.Now;
				if (res.LoginOk)
				{
					_loginState = 1;
				}
				else if (res.Error == "auth")
				{
					_loginState = 2;
				}
				else if (res.Error == "nocookie")
				{
					_loginState = 3;
				}
				else if (res.Error == "network")
				{
					_loginState = 4;
				}
				if (res.NewTitles.Count > 0)
				{
					_store.Save();
					if (res.NewTitles.Count == 1)
					{
						Toast("\ud83c\udf81 喜加一！", "已领取 " + res.NewTitles[0] + "，已加入 Steam 库");
					}
					else
					{
						Toast("\ud83c\udf81 喜加一 ×" + res.NewTitles.Count, "已领取：" + string.Join("、", res.NewTitles.ToArray()));
					}
				}
				else if (!manual && res.Error == "auth")
				{
					Toast("Steam 登录需要更新", "打开喜加一助手 → 设置，重新登录 Steam");
				}
				if (res.Failed > 0)
				{
					AddLog($"\u0002有 {res.Failed} 个游戏未能自动领取，可去商店页手动点一下");
				}
			}
			catch (Exception ex)
			{
				Config.LogError("RunCheckSafe: " + ex);
			}
		}
		finally
		{
			_checking = false;
			SetCheckingUI(checking: false);
			UpdateStatusLabels();
			UpdateStats();
			UpdateTrayText();
		}
	}

	private void SetCheckingUI(bool checking)
	{
		_btnCheck.IsEnabled = !checking;
		_btnCheck.Content = (checking ? "检查中…" : "立即检查");
		_btnSettings.IsEnabled = !checking;
	}

	private void UpdateStatusLabels()
	{
		string text = $"每 {_cfg.IntervalHours} 小时自动检查";
		_intervalLabel.Text = text + " · 领到会弹通知";
		System.Windows.Media.Color color;
		string text2;
		if (_loginState == 1)
		{
			color = Config.FromHex("#34D399");
			text2 = "● 已登录 · " + text;
		}
		else if (_loginState == 2)
		{
			color = Config.FromHex("#F87171");
			text2 = "● 凭证失效，请在设置里更新";
		}
		else if (_loginState == 3)
		{
			color = Config.FromHex("#FBBF24");
			text2 = "● Steam 尚未登录，请打开设置";
		}
		else if (_loginState == 4)
		{
			color = Config.FromHex("#FBBF24");
			text2 = "● 网络异常：代理没在跑？可在设置里配置代理";
		}
		else
		{
			color = System.Windows.Media.Color.FromRgb(148, 163, 184);
			text2 = "● " + text;
		}
		_loginChip.Text = text2;
		_loginChip.Foreground = new SolidColorBrush(color);
	}

	private void UpdateStats()
	{
		_stClaimed.Text = $"{_store.Count} 个";
		_stLast.Text = (_lastCheck.HasValue ? _lastCheck.Value.ToString("HH:mm") : "—");
		_stNext.Text = (_checking ? "检查中…" : (_nextCheck.HasValue ? _nextCheck.Value.ToString("HH:mm") : "—"));
	}

	private void UpdateTrayText()
	{
		try
		{
			string text = (_checking ? "检查中" : (_nextCheck.HasValue ? ("下次 " + _nextCheck.Value.ToString("HH:mm")) : "待命"));
			_tray.Text = "喜加一助手 · " + text;
		}
		catch
		{
		}
	}

	private void OpenSettings()
	{
		SettingsWindow settingsWindow = new SettingsWindow(_cfg);
		settingsWindow.Owner = this;
		SettingsWindow settingsWindow2 = settingsWindow;
		settingsWindow2.ShowDialog();
		if (settingsWindow2.Saved)
		{
			_nextCheck = DateTime.Now.AddHours(_cfg.IntervalHours);
			UpdateStatusLabels();
			UpdateStats();
			UpdateTrayText();
			AddLog(string.Format("\u0002设置已保存：{0}", (_cfg.Cookie.Length > 0 || SteamAuth.HasRefreshToken()) ? $"每 {_cfg.IntervalHours} 小时自动检查" : "Steam 未登录，请在设置中登录"));
		}
	}

	private void InitTray()
	{
		_tray = new NotifyIcon();
		_tray.Icon = GetAppIcon();
		_tray.Text = "喜加一助手";
		_tray.Visible = true;
		_menuHost = new Window
		{
			Width = 1.0,
			Height = 1.0,
			WindowStyle = WindowStyle.None,
			ShowInTaskbar = false,
			ShowActivated = false,
			AllowsTransparency = true,
			Background = System.Windows.Media.Brushes.Transparent,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -32000.0,
			Top = -32000.0,
			Focusable = false
		};
		_menuHost.Show();
		_trayMenu = BuildTrayMenu();
		_trayMenu.Closed += delegate
		{
			_menuHost.Hide();
		};
		_tray.MouseClick += delegate(object s, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				ShowFromTray();
			}
			else if (e.Button == MouseButtons.Right)
			{
				OpenTrayMenu();
			}
		};
		_tray.BalloonTipClicked += delegate
		{
			ShowFromTray();
		};
	}

	private void OpenTrayMenu()
	{
		_miAutoStart.Header = (Autostart.Enabled() ? "开机自启：开" : "开机自启：关");
		_menuHost.Show();
		_menuHost.Activate();
		_trayMenu.PlacementTarget = _menuHost;
		_trayMenu.Placement = PlacementMode.MousePoint;
		_trayMenu.IsOpen = true;
	}

	private System.Windows.Controls.ContextMenu BuildTrayMenu()
	{
		System.Windows.Controls.ContextMenu contextMenu = new System.Windows.Controls.ContextMenu();
		contextMenu.Placement = PlacementMode.MousePoint;
		contextMenu.FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI");
		contextMenu.FontSize = 12.0;
		contextMenu.Foreground = Ui.ColorBrush("#E2E8F0");
		contextMenu.Background = System.Windows.Media.Brushes.Transparent;
		contextMenu.BorderThickness = new Thickness(0.0);
		contextMenu.Padding = new Thickness(0.0);
		System.Windows.Controls.ContextMenu contextMenu2 = contextMenu;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(System.Windows.Controls.ContextMenu));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "mbd");
		frameworkElementFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(System.Windows.Media.Color.FromArgb(245, 17, 26, 46)));
		frameworkElementFactory.SetValue(Border.BorderBrushProperty, new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		frameworkElementFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1.0));
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(12.0));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new Thickness(6.0));
		frameworkElementFactory.SetValue(UIElement.EffectProperty, new DropShadowEffect
		{
			BlurRadius = 24.0,
			ShadowDepth = 4.0,
			Opacity = 0.45,
			Color = Colors.Black
		});
		frameworkElementFactory.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
		controlTemplate.VisualTree = frameworkElementFactory;
		contextMenu2.Template = controlTemplate;
		_miCheck = MakeMenuItem("立即检查", delegate
		{
			base.Dispatcher.BeginInvoke(new Action(ForceCheck));
		});
		contextMenu2.Items.Add(_miCheck);
		contextMenu2.Items.Add(MakeMenuItem("显示主界面", delegate
		{
			ShowFromTray();
		}));
		contextMenu2.Items.Add(MakeMenuItem("打开 Epic 免费游戏", delegate { EpicClient.OpenStore(); }));
		_miAutoStart = MakeMenuItem("开机自启", delegate
		{
			bool flag = !Autostart.Enabled();
			Autostart.Set(flag);
			_miAutoStart.Header = (flag ? "开机自启：开" : "开机自启：关");
		});
		contextMenu2.Items.Add(_miAutoStart);
		contextMenu2.Items.Add(MakeSeparator());
		contextMenu2.Items.Add(MakeMenuItem("退出", delegate
		{
			ReallyQuit();
		}, danger: true));
		return contextMenu2;
	}

	private System.Windows.Controls.MenuItem MakeMenuItem(string text, Action onClick, bool danger = false)
	{
		System.Windows.Controls.MenuItem menuItem = new System.Windows.Controls.MenuItem();
		menuItem.Header = text;
		System.Windows.Controls.MenuItem menuItem2 = menuItem;
		ControlTemplate controlTemplate = new ControlTemplate(typeof(System.Windows.Controls.MenuItem));
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Border), "ib");
		frameworkElementFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8.0));
		frameworkElementFactory.SetValue(Border.PaddingProperty, new Thickness(12.0, 7.0, 26.0, 7.0));
		frameworkElementFactory.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
		FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(ContentPresenter));
		frameworkElementFactory2.SetValue(ContentPresenter.ContentSourceProperty, "Header");
		frameworkElementFactory.AppendChild(frameworkElementFactory2);
		controlTemplate.VisualTree = frameworkElementFactory;
		Trigger trigger = new Trigger();
		trigger.Property = System.Windows.Controls.MenuItem.IsHighlightedProperty;
		trigger.Value = true;
		Trigger trigger2 = trigger;
		trigger2.Setters.Add(new Setter(Border.BackgroundProperty, danger ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(46, 239, 68, 68)) : new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue)), "ib"));
		controlTemplate.Triggers.Add(trigger2);
		if (danger)
		{
			Trigger trigger3 = new Trigger();
			trigger3.Property = System.Windows.Controls.MenuItem.IsHighlightedProperty;
			trigger3.Value = true;
			Trigger trigger4 = trigger3;
			trigger4.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, new SolidColorBrush(Config.FromHex("#FCA5A5"))));
			controlTemplate.Triggers.Add(trigger4);
		}
		Trigger trigger5 = new Trigger();
		trigger5.Property = UIElement.IsEnabledProperty;
		trigger5.Value = false;
		Trigger trigger6 = trigger5;
		trigger6.Setters.Add(new Setter(UIElement.OpacityProperty, 0.35));
		controlTemplate.Triggers.Add(trigger6);
		menuItem2.Template = controlTemplate;
		menuItem2.Background = System.Windows.Media.Brushes.Transparent;
		menuItem2.Click += delegate
		{
			onClick();
		};
		return menuItem2;
	}

	private Separator MakeSeparator()
	{
		Separator separator = new Separator();
		separator.Margin = new Thickness(8.0, 5.0, 8.0, 5.0);
		separator.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		return separator;
	}

	private void Toast(string title, string body)
	{
		try
		{
			_tray.BalloonTipTitle = title;
			_tray.BalloonTipText = body;
			_tray.BalloonTipIcon = ToolTipIcon.None;
			_tray.ShowBalloonTip(8000);
		}
		catch (Exception ex)
		{
			Config.LogError("托盘通知失败: " + ex.Message);
		}
	}

	private void ShowFromTray()
	{
		Show();
		base.WindowState = WindowState.Normal;
		Activate();
	}

	private void HideToTray()
	{
		Hide();
		if (!_hideTipShown)
		{
			_hideTipShown = true;
			Toast("喜加一助手在后台运行", $"每 {_cfg.IntervalHours} 小时自动检查限时免费游戏，领到会通知你。");
		}
	}

	private void ReallyQuit()
	{
		_quit = true;
		_store.Save();
		if (_tray != null)
		{
			_tray.Visible = false;
		}
		Close();
		System.Windows.Application.Current.Shutdown();
	}

	private void OnClosing(object sender, CancelEventArgs e)
	{
		if (!_quit)
		{
			e.Cancel = true;
			HideToTray();
		}
		else if (_tray != null)
		{
			_tray.Dispose();
		}
	}

	private ImageSource GetAppIconSource()
	{
		BitmapSource bitmapSource = Imaging.CreateBitmapSourceFromHIcon(GetAppIcon().Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
		bitmapSource.Freeze();
		return bitmapSource;
	}

	private Icon RenderIcon(int size)
	{
		int num = size * 4;
		using Bitmap image = new Bitmap(num, num);
		using (Graphics graphics = Graphics.FromImage(image))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num2 = (float)num / 24f;
			RectangleF r = new RectangleF(1f * num2, 1f * num2, 22f * num2, 22f * num2);
			using (GraphicsPath path = RoundedRect(r, 7.875f * num2))
			{
				using System.Drawing.Drawing2D.LinearGradientBrush brush = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(0f, 0f, num, num), System.Drawing.Color.FromArgb(244, 63, 94), System.Drawing.Color.FromArgb(251, 146, 60), 45f);
				graphics.FillPath(brush, path);
			}
			using System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.White, 2f * num2);
			pen.StartCap = LineCap.Round;
			pen.EndCap = LineCap.Round;
			pen.LineJoin = LineJoin.Round;
			using (GraphicsPath path2 = RoundedRect(new RectangleF(3f * num2, 8f * num2, 18f * num2, 4f * num2), 1f * num2))
			{
				graphics.DrawPath(pen, path2);
			}
			graphics.DrawLine(pen, 12f * num2, 8f * num2, 12f * num2, 21f * num2);
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				graphicsPath.StartFigure();
				graphicsPath.AddLine(19f * num2, 12f * num2, 19f * num2, 19f * num2);
				graphicsPath.AddArc(15f * num2, 17f * num2, 4f * num2, 4f * num2, 0f, 90f);
				graphicsPath.AddLine(17f * num2, 21f * num2, 7f * num2, 21f * num2);
				graphicsPath.AddArc(5f * num2, 17f * num2, 4f * num2, 4f * num2, 90f, 90f);
				graphicsPath.AddLine(5f * num2, 19f * num2, 5f * num2, 12f * num2);
				graphics.DrawPath(pen, graphicsPath);
			}
			graphics.DrawEllipse(pen, 5f * num2, 3f * num2, 5f * num2, 5f * num2);
			graphics.DrawEllipse(pen, 14f * num2, 3f * num2, 5f * num2, 5f * num2);
			graphics.DrawLines(pen, QuadPts(7.5f, 3f, 8.6f, 6.9f, 12f, 8f, num2, 14));
			graphics.DrawLines(pen, QuadPts(16.5f, 3f, 15.4f, 6.9f, 12f, 8f, num2, 14));
		}
		using Bitmap bitmap = new Bitmap(size, size);
		using (Graphics graphics2 = Graphics.FromImage(bitmap))
		{
			graphics2.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics2.DrawImage(image, 0, 0, size, size);
		}
		return System.Drawing.Icon.FromHandle(bitmap.GetHicon());
	}

	private static PointF[] QuadPts(float x0, float y0, float cx, float cy, float x1, float y1, float k, int n)
	{
		PointF[] array = new PointF[n + 1];
		for (int i = 0; i <= n; i++)
		{
			float num = (float)i / (float)n;
			float num2 = 1f - num;
			ref PointF reference = ref array[i];
			reference = new PointF((num2 * num2 * x0 + 2f * num2 * num * cx + num * num * x1) * k, (num2 * num2 * y0 + 2f * num2 * num * cy + num * num * y1) * k);
		}
		return array;
	}

	private static GraphicsPath RoundedRect(RectangleF r, float rad)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		float num = rad * 2f;
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	private Icon GetAppIcon()
	{
		if (_appIcon != null)
		{
			return _appIcon;
		}
		try { _appIcon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); }
		catch { }
		if (_appIcon != null) return _appIcon;
		int num = SystemInformation.SmallIconSize.Width;
		if (num < 16)
		{
			num = 16;
		}
		_appIcon = RenderIcon(num);
		return _appIcon;
	}

	private void OnSourceInit()
	{
		try
		{
			IntPtr handle = new WindowInteropHelper(this).Handle;
			Glass.Apply(this, _veil);
			SetProp(handle, "System.AppUserModel.ID", Marshal.StringToHGlobalUni("whits.SteamXiJiaYi"));
			if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("STEAM_XIJIAYI_DATA_DIR"))) AumIdShortcut.Ensure();
		}
		catch (Exception ex)
		{
			Config.LogError("初始化失败: " + ex.Message);
		}
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool SetProp(IntPtr hWnd, string lpString, IntPtr hData);
}
