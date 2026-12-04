using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ticktick_WPF.Views.TabBar;

// 头像裁剪窗口:载入图片 -> 滚轮/滑杆缩放 -> 拖动选区 -> 裁剪为正方形 PNG
public class CropAvatarWindow : Window
{
	private readonly BitmapImage _source;
	private readonly Image _image;
	private readonly Canvas _stage;
	private readonly Rectangle[] _masks = new Rectangle[4];
	private readonly Rectangle _selBorder;
	private readonly Slider _zoom;
	private double _scale = 1.0;
	private double _offX, _offY;
	private double _selX, _selY, _selSize;
	private bool _dragSel;
	private bool _dragImg;
	private Point _lastMouse;
	private const double StageSize = 480;

	public bool Confirmed { get; private set; }

	public CropAvatarWindow(BitmapImage source)
	{
		_source = source;
		Title = "裁剪头像";
		Width = 580;
		Height = 680;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ResizeMode = ResizeMode.NoResize;
		WindowStyle = WindowStyle.ToolWindow;
		Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xF3, 0xF6));

		var root = new StackPanel { Margin = new Thickness(20) };
		var frame = new Border
		{
			Width = StageSize,
			Height = StageSize,
			Background = new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xEE)),
			HorizontalAlignment = HorizontalAlignment.Center,
			ClipToBounds = true
		};
		_stage = new Canvas { Width = StageSize, Height = StageSize, ClipToBounds = true };
		_image = new Image { Source = _source };
		_stage.Children.Add(_image);
		for (int i = 0; i < 4; i++)
		{
			_masks[i] = new Rectangle
			{
				Fill = new SolidColorBrush(Color.FromArgb(0x66, 0x10, 0x10, 0x10)),
				IsHitTestVisible = false
			};
			_stage.Children.Add(_masks[i]);
		}
		_selBorder = new Rectangle
		{
			Stroke = new SolidColorBrush(Color.FromRgb(0x47, 0x72, 0xFA)),
			StrokeThickness = 2,
			Fill = Brushes.Transparent,
			Cursor = Cursors.SizeAll
		};
		_stage.Children.Add(_selBorder);
		frame.Child = _stage;
		root.Children.Add(frame);

		var zoomRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
		zoomRow.Children.Add(new TextBlock { Text = "缩放", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
		_zoom = new Slider { Width = 320, Minimum = 0.2, Maximum = 6, Value = 1, VerticalAlignment = VerticalAlignment.Center };
		_zoom.ValueChanged += (s, e) => { _scale = _zoom.Value; LayoutImage(); };
		zoomRow.Children.Add(_zoom);
		root.Children.Add(zoomRow);

		var hint = new TextBlock
		{
			Text = "拖动方框选择区域,滑杆缩放图片;方框大小即输出尺寸(正方形)",
			FontSize = 11,
			Foreground = Brushes.Gray,
			TextAlignment = TextAlignment.Center,
			Margin = new Thickness(0, 8, 0, 0)
		};
		root.Children.Add(hint);

		var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
		var cancel = new Button { Content = "取消", Width = 110, Height = 34, Margin = new Thickness(0, 0, 16, 0) };
		var ok = new Button
		{
			Content = "确认裁剪",
			Width = 150,
			Height = 34,
			BorderThickness = new Thickness(0),
			Background = new SolidColorBrush(Color.FromRgb(0x47, 0x72, 0xFA)),
			Foreground = Brushes.White
		};
		cancel.Click += (s, e) => { Confirmed = false; Close(); };
		ok.Click += (s, e) => { Confirmed = true; Close(); };
		btns.Children.Add(cancel);
		btns.Children.Add(ok);
		root.Children.Add(btns);

		Content = root;

		_stage.MouseLeftButtonDown += StageMouseDown;
		_stage.MouseMove += StageMouseMove;
		_stage.MouseLeftButtonUp += StageMouseUp;
		_stage.MouseWheel += StageMouseWheel;
		Loaded += (s, e) => InitLayout();
	}

	private void InitLayout()
	{
		double fit = Math.Min(StageSize / _source.PixelWidth, StageSize / _source.PixelHeight);
		_scale = fit;
		_zoom.Minimum = fit * 0.5;
		_zoom.Maximum = fit * 6;
		_zoom.Value = fit;
		LayoutImage();
	}

	private void LayoutImage()
	{
		double w = _source.PixelWidth * _scale;
		double h = _source.PixelHeight * _scale;
		_offX = (StageSize - w) / 2.0;
		_offY = (StageSize - h) / 2.0;
		Canvas.SetLeft(_image, _offX);
		Canvas.SetTop(_image, _offY);
		_image.Width = w;
		_image.Height = h;
		if (_selSize <= 0)
		{
			_selSize = Math.Min(StageSize, Math.Min(w, h)) * 0.7;
			_selX = (StageSize - _selSize) / 2.0;
			_selY = (StageSize - _selSize) / 2.0;
		}
		ClampSelection();
		DrawOverlay();
	}

	private void ClampSelection()
	{
		_selSize = Math.Min(_selSize, Math.Min(StageSize, Math.Max(40, Math.Min(_source.PixelWidth * _scale, _source.PixelHeight * _scale))));
		_selX = Math.Max(0, Math.Min(_selX, StageSize - _selSize));
		_selY = Math.Max(0, Math.Min(_selY, StageSize - _selSize));
	}

	private void DrawOverlay()
	{
		double r = _selX + _selSize, b = _selY + _selSize;
		SetMask(_masks[0], 0, 0, StageSize, _selY);
		SetMask(_masks[1], 0, b, StageSize, StageSize - b);
		SetMask(_masks[2], 0, _selY, _selX, _selSize);
		SetMask(_masks[3], r, _selY, StageSize - r, _selSize);
		Canvas.SetLeft(_selBorder, _selX);
		Canvas.SetTop(_selBorder, _selY);
		_selBorder.Width = _selSize;
		_selBorder.Height = _selSize;
	}

	private static void SetMask(Rectangle rect, double x, double y, double w, double h)
	{
		if (w < 0) w = 0;
		if (h < 0) h = 0;
		Canvas.SetLeft(rect, x);
		Canvas.SetTop(rect, y);
		rect.Width = w;
		rect.Height = h;
	}

	private void StageMouseDown(object sender, MouseButtonEventArgs e)
	{
		var pos = e.GetPosition(_stage);
		bool inSel = pos.X >= _selX && pos.X <= _selX + _selSize && pos.Y >= _selY && pos.Y <= _selY + _selSize;
		_dragSel = inSel;
		_dragImg = !inSel;
		_lastMouse = pos;
		_stage.CaptureMouse();
	}

	private void StageMouseMove(object sender, MouseEventArgs e)
	{
		if (!_dragSel && !_dragImg) return;
		var pos = e.GetPosition(_stage);
		double dx = pos.X - _lastMouse.X;
		double dy = pos.Y - _lastMouse.Y;
		if (_dragSel)
		{
			_selX += dx;
			_selY += dy;
			ClampSelection();
		}
		else
		{
			_offX += dx;
			_offY += dy;
			Canvas.SetLeft(_image, _offX);
			Canvas.SetTop(_image, _offY);
		}
		_lastMouse = pos;
		DrawOverlay();
	}

	private void StageMouseUp(object sender, MouseButtonEventArgs e)
	{
		_dragSel = false;
		_dragImg = false;
		_stage.ReleaseMouseCapture();
	}

	private void StageMouseWheel(object sender, MouseWheelEventArgs e)
	{
		_zoom.Value = Math.Max(_zoom.Minimum, Math.Min(_zoom.Maximum, _zoom.Value + e.Delta / 120.0 * _zoom.Value * 0.1));
	}

	public BitmapSource GetCropped()
	{
		double w = _source.PixelWidth * _scale;
		double h = _source.PixelHeight * _scale;
		int sx = (int)Math.Max(0, Math.Round((_selX - _offX) / _scale));
		int sy = (int)Math.Max(0, Math.Round((_selY - _offY) / _scale));
		int size = (int)Math.Round(_selSize / _scale);
		size = Math.Min(size, _source.PixelWidth - sx);
		size = Math.Min(size, _source.PixelHeight - sy);
		if (size <= 0) return null;
		var rect = new Int32Rect(sx, sy, size, size);
		return new CroppedBitmap(_source, rect);
	}

	public byte[] GetCroppedPng()
	{
		var src = GetCropped();
		if (src == null) return null;
		var encoder = new PngBitmapEncoder();
		encoder.Frames.Add(BitmapFrame.Create(src));
		using var ms = new MemoryStream();
		encoder.Save(ms);
		return ms.ToArray();
	}
}
