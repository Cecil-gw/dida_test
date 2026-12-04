using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ticktick_WPF.Resource;

namespace ticktick_WPF;

// 本地版登录门:首次使用设置本地账号密码,之后每次启动验证。凭据仅保存在本机。
public static class LocalLoginGate
{
	private class AuthData
	{
		public string user { get; set; }
		public string salt { get; set; }
		public string hash { get; set; }
	}

	private static string FilePath => System.IO.Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LocalTasks", "local_auth.json");

	private static string LogPath => System.IO.Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LocalTasks", "gate_debug.log");

	private const int MaxFails = 5;
	private static int _fails;

	private static void Log(string msg)
	{
		try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n"); } catch { }
	}

	private static string Hash(string salt, string password)
	{
		using var sha = SHA256.Create();
		return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + "::" + password)));
	}

	private static AuthData Load()
	{
		try
		{
			if (!File.Exists(FilePath)) return null;
			return Newtonsoft.Json.JsonConvert.DeserializeObject<AuthData>(File.ReadAllText(FilePath));
		}
		catch { return null; }
	}

	private static void Save(AuthData data)
	{
		var dir = System.IO.Path.GetDirectoryName(FilePath);
		if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
		File.WriteAllText(FilePath, Newtonsoft.Json.JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.Indented));
	}

	public static bool HasCredentials()
	{
		var a = Load();
		return a != null && !string.IsNullOrEmpty(a.hash);
	}

	public static string GetSavedUser()
	{
		return Load()?.user ?? "Local";
	}

	// 返回 null=成功,否则为错误信息
	public static string RegisterUser(string user, string pw)
	{
		if (string.IsNullOrWhiteSpace(user)) return "请输入账号";
		if (string.IsNullOrEmpty(pw) || pw.Length < 4) return "密码至少 4 位";
		var salt = Guid.NewGuid().ToString("N");
		Save(new AuthData { user = user.Trim(), salt = salt, hash = Hash(salt, pw) });
		try
		{
			LocalSettings.Settings.LoginUserName = user.Trim();
			LocalSettings.Settings.Save();
		}
		catch { }
		return null;
	}

	public static bool VerifyPassword(string pw)
	{
		var a = Load();
		if (a == null || string.IsNullOrEmpty(a.hash)) return true;
		return Hash(a.salt, pw ?? "") == a.hash;
	}

	public static void Show()
	{
		Log("gate start");
		try
		{
			var auth = Load();
			bool ok = (auth == null || string.IsNullOrEmpty(auth.hash))
				? RunRegister()
				: RunLogin(auth);
			Log("gate result ok=" + ok);
			if (!ok) Environment.Exit(0);
		}
		catch (Exception ex)
		{
			Log("gate exception: " + ex);
		}
		Log("gate passed, continue startup");
	}

	// ---------- 视觉:仿原版登录界面的浅色卡片风格 ----------
	private static readonly Color Accent = Color.FromRgb(0x47, 0x72, 0xFA);

	private static Border Card(double radius = 10)
	{
		var b = new Border
		{
			CornerRadius = new CornerRadius(radius),
			Background = Brushes.White,
			BorderBrush = new SolidColorBrush(Color.FromRgb(0xE3, 0xE6, 0xEC)),
			BorderThickness = new Thickness(1)
		};
		return b;
	}

	private static Button PrimaryButton(string text)
	{
		var btn = new Button
		{
			Content = text,
			Height = 40,
			FontSize = 14,
			FontWeight = FontWeights.Medium,
			Cursor = Cursors.Hand,
			IsDefault = true,
			BorderThickness = new Thickness(0),
			Background = new SolidColorBrush(Accent),
			Foreground = Brushes.White,
			Margin = new Thickness(0, 18, 0, 0)
		};
		var style = new Style(typeof(Button));
		var tpl = new ControlTemplate(typeof(Button));
		var border = new FrameworkElementFactory(typeof(Border));
		border.Name = "bd";
		border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
		border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		var content = new FrameworkElementFactory(typeof(ContentPresenter));
		content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
		border.AppendChild(content);
		tpl.VisualTree = border;
		var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
		hover.Setters.Add(new Setter(Control.OpacityProperty, 0.9));
		var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
		pressed.Setters.Add(new Setter(Control.OpacityProperty, 0.8));
		tpl.Triggers.Add(hover);
		tpl.Triggers.Add(pressed);
		style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
		btn.Style = style;
		return btn;
	}

	private static FrameworkElement InputBox(bool password, string placeholder)
	{
		var host = new Border
		{
			CornerRadius = new CornerRadius(8),
			Background = new SolidColorBrush(Color.FromRgb(0xF4, 0xF5, 0xF7)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xE3, 0xE9)),
			BorderThickness = new Thickness(1),
			Height = 40
		};
		if (password)
		{
			var pb = new PasswordBox
			{
				VerticalContentAlignment = VerticalAlignment.Center,
				FontSize = 13,
				BorderThickness = new Thickness(0),
				Background = Brushes.Transparent,
				Margin = new Thickness(10, 0, 10, 0)
			};
			pb.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, placeholder);
			host.Child = pb;
			host.Tag = pb;
		}
		else
		{
			var tb = new TextBox
			{
				VerticalContentAlignment = VerticalAlignment.Center,
				FontSize = 13,
				BorderThickness = new Thickness(0),
				Background = Brushes.Transparent,
				Margin = new Thickness(10, 0, 10, 0)
			};
			host.Child = tb;
			host.Tag = tb;
		}
		return host;
	}

	private static TextBlock Label(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = 12,
			Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x70, 0x78)),
			Margin = new Thickness(2, 0, 0, 5)
		};
	}

	private static void ShowErr(TextBlock tb, string msg)
	{
		tb.Text = msg;
		tb.Visibility = Visibility.Visible;
	}

	private static Window BuildWindow(string title, string subtitle, out TextBox userBox, out PasswordBox passBox, out PasswordBox confirmBox, out TextBlock error, out Button okBtn)
	{
		var win = new Window
		{
			Title = title,
			Width = 400,
			SizeToContent = SizeToContent.Height,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			ResizeMode = ResizeMode.NoResize,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = false,
			Background = new SolidColorBrush(Color.FromRgb(0xEC, 0xEE, 0xF2))
		};
		var outer = new StackPanel { Margin = new Thickness(36, 40, 36, 36) };
		var card = Card(14);
		var stack = new StackPanel { Margin = new Thickness(30, 28, 30, 26) };
		card.Child = stack;
		outer.Children.Add(card);
		var logo = new Border
		{
			Width = 52,
			Height = 52,
			CornerRadius = new CornerRadius(26),
			Background = new SolidColorBrush(Accent),
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0, 0, 0, 10)
		};
		logo.Child = new TextBlock
		{
			Text = "滴",
			FontSize = 24,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		stack.Children.Add(logo);
		stack.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = 19,
			FontWeight = FontWeights.SemiBold,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0, 0, 0, 4)
		});
		stack.Children.Add(new TextBlock
		{
			Text = subtitle,
			FontSize = 12,
			Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x8F, 0x99)),
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			Margin = new Thickness(0, 0, 0, 18)
		});

		stack.Children.Add(Label("账号"));
		var userHost = InputBox(password: false, "账号");
		stack.Children.Add(userHost);
		userBox = (TextBox)userHost.Tag;

		stack.Children.Add(Label("密码"));
		var passHost = InputBox(password: true, "密码");
		stack.Children.Add(passHost);
		passBox = (PasswordBox)passHost.Tag;

		if (title.Contains("设置"))
		{
			stack.Children.Add(Label("确认密码"));
			var cHost = InputBox(password: true, "确认密码");
			stack.Children.Add(cHost);
			confirmBox = (PasswordBox)cHost.Tag;
		}
		else
		{
			confirmBox = null;
		}

		error = new TextBlock
		{
			Foreground = new SolidColorBrush(Color.FromRgb(0xE5, 0x4D, 0x42)),
			FontSize = 12,
			Margin = new Thickness(2, 8, 0, 0),
			Visibility = Visibility.Collapsed,
			TextWrapping = TextWrapping.Wrap
		};
		stack.Children.Add(error);
		okBtn = PrimaryButton("确 定");
		stack.Children.Add(okBtn);
		win.Content = outer;
		var first = userBox;
		win.Loaded += (s2, e2) => first.Focus();
		win.MouseLeftButtonDown += (s2, e2) => { win.DragMove(); };
		return win;
	}

	public static bool RunRegister()
	{
		bool ok = false;
		Log("register begin");
		var win = BuildWindow("设置本地账号",
			"首次使用:设置仅保存在本机的账号和密码(至少 4 位),之后每次启动需输入以进入软件。",
			out var userBox, out var passBox, out var confirmBox, out var error, out var okBtn);
		userBox.Text = "Local";

		void TrySubmit()
		{
			string user = userBox.Text.Trim();
			string pw = passBox.Password ?? "";
			string pw2 = confirmBox?.Password ?? "";
			Log("register submit user=" + user + " pwLen=" + pw.Length);
			if (user.Length == 0) { ShowErr(error, "请输入账号"); return; }
			if (pw.Length < 4) { ShowErr(error, "密码至少 4 位"); return; }
			if (pw != pw2) { ShowErr(error, "两次输入的密码不一致"); return; }
			var salt = Guid.NewGuid().ToString("N");
			Save(new AuthData { user = user, salt = salt, hash = Hash(salt, pw) });
			try
			{
				LocalSettings.Settings.LoginUserName = user;
				LocalSettings.Settings.Save();
			}
			catch { }
			Log("register saved");
			ok = true;
			win.Close();
		}
		okBtn.Click += (s, e) => TrySubmit();
		passBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) TrySubmit(); };
		confirmBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) TrySubmit(); };
		win.ShowDialog();
		Log("register dialog closed ok=" + ok);
		return ok;
	}

	private static bool RunLogin(AuthData auth)
	{
		bool ok = false;
		Log("login begin");
		var win = BuildWindow("本地账号登录",
			"输入本地账号密码进入(共 " + MaxFails + " 次机会,超过后软件将退出)。",
			out var userBox, out var passBox, out _, out var error, out var okBtn);
		userBox.Text = auth.user ?? "Local";
		userBox.IsReadOnly = true;

		void TrySubmit()
		{
			string pw = passBox.Password ?? "";
			Log("login submit pwLen=" + pw.Length);
			if (Hash(auth.salt, pw) == auth.hash)
			{
				Log("login success");
				ok = true;
				win.Close();
				return;
			}
			_fails++;
			Log("login fail count=" + _fails);
			if (_fails >= MaxFails)
			{
				ShowErr(error, "尝试次数过多,软件即将退出");
				win.Dispatcher.InvokeAsync(async delegate
				{
					await System.Threading.Tasks.Task.Delay(1200);
					Environment.Exit(0);
				});
				return;
			}
			ShowErr(error, "密码错误,还可尝试 " + (MaxFails - _fails) + " 次");
			passBox.Clear();
			passBox.Focus();
		}
		okBtn.Click += (s, e) => TrySubmit();
		passBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) TrySubmit(); };
		win.ShowDialog();
		Log("login dialog closed ok=" + ok);
		return ok;
	}
}
