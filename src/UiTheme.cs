using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DuApiCodexZh
{
    internal static class UiTheme
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // Original DuApi Midnight-Slate + Electric Cyan/Blue Palette
        public static readonly SolidColorBrush WindowBg = MakeBrush("#0A0F1C");
        public static readonly SolidColorBrush ChromeBg = MakeBrush("#0D1424");
        public static readonly SolidColorBrush ChromeBorder = MakeBrush("#1B263B");

        public static readonly SolidColorBrush CardBg = MakeBrush("#111A2E");
        public static readonly SolidColorBrush CardBorder = MakeBrush("#1E2D4A");
        public static readonly SolidColorBrush TileBg = MakeBrush("#0B1222");
        public static readonly SolidColorBrush TileBorder = MakeBrush("#18253E");

        public static readonly SolidColorBrush ConsoleBg = MakeBrush("#070B14");
        public static readonly SolidColorBrush ConsoleHeaderBg = MakeBrush("#0D1526");
        public static readonly SolidColorBrush ConsoleBorder = MakeBrush("#17233B");

        public static readonly SolidColorBrush TextPrimary = MakeBrush("#F1F5F9");
        public static readonly SolidColorBrush TextSecondary = MakeBrush("#94A3B8");
        public static readonly SolidColorBrush TextMuted = MakeBrush("#64748B");

        public static readonly SolidColorBrush CyanPrimary = MakeBrush("#22D3EE");
        public static readonly SolidColorBrush SkyAccent = MakeBrush("#38BDF8");
        public static readonly SolidColorBrush EmeraldAccent = MakeBrush("#10B981");
        public static readonly SolidColorBrush AmberAccent = MakeBrush("#F59E0B");
        public static readonly SolidColorBrush RoseAccent = MakeBrush("#F43F5E");

        public static readonly SolidColorBrush CyanTintBg = MakeBrush("#0E283A");
        public static readonly SolidColorBrush CyanTintBorder = MakeBrush("#164E63");
        public static readonly SolidColorBrush EmeraldTintBg = MakeBrush("#0B2A25");
        public static readonly SolidColorBrush EmeraldTintBorder = MakeBrush("#145345");
        public static readonly SolidColorBrush AmberTintBg = MakeBrush("#2C2210");
        public static readonly SolidColorBrush AmberTintBorder = MakeBrush("#5C4315");
        public static readonly SolidColorBrush RoseTintBg = MakeBrush("#2E121B");
        public static readonly SolidColorBrush RoseTintBorder = MakeBrush("#631E32");

        public static readonly SolidColorBrush SubtleBtnBg = MakeBrush("#141F36");
        public static readonly SolidColorBrush SubtleBtnHover = MakeBrush("#1B2A48");
        public static readonly SolidColorBrush SubtleBtnPressed = MakeBrush("#101A2E");
        public static readonly SolidColorBrush SubtleBtnBorder = MakeBrush("#243659");

        public static readonly SolidColorBrush DisabledBg = MakeBrush("#1E293B");
        public static readonly SolidColorBrush DisabledText = MakeBrush("#64748B");

        public static readonly SolidColorBrush LogInfo = MakeBrush("#CBD5E1");
        public static readonly SolidColorBrush LogSuccess = MakeBrush("#34D399");
        public static readonly SolidColorBrush LogWarning = MakeBrush("#FBBF24");
        public static readonly SolidColorBrush LogError = MakeBrush("#FB7185");

        public static readonly Brush BrandGradient = MakeHorizontalGradient("#06B6D4", "#2563EB");
        public static readonly Brush BrandGradientHover = MakeHorizontalGradient("#22D3EE", "#3B82F6");
        public static readonly Brush BrandGradientPressed = MakeHorizontalGradient("#0891B2", "#1D4ED8");

        public static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Segoe UI");
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI");

        public static SolidColorBrush MakeBrush(string hex)
        {
            SolidColorBrush b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            if (b != null && b.CanFreeze)
            {
                b.Freeze();
            }
            return b;
        }

        public static LinearGradientBrush MakeHorizontalGradient(string leftHex, string rightHex)
        {
            Color c1 = (Color)ColorConverter.ConvertFromString(leftHex);
            Color c2 = (Color)ColorConverter.ConvertFromString(rightHex);
            LinearGradientBrush g = new LinearGradientBrush(c1, c2, new Point(0, 0.5), new Point(1, 0.5));
            if (g.CanFreeze)
            {
                g.Freeze();
            }
            return g;
        }

        public static void EnableDarkTitleBar(Window window)
        {
            if (window == null)
            {
                return;
            }
            window.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    if (hwnd == IntPtr.Zero)
                    {
                        return;
                    }
                    int enabled = 1;
                    int hr = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
                    if (hr != 0)
                    {
                        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref enabled, sizeof(int));
                    }
                }
                catch
                {
                }
            };
        }

        public static ImageSource LoadEmbeddedImage(string resourceSuffix)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                Stream stream = asm.GetManifestResourceStream(resourceSuffix);
                if (stream == null)
                {
                    string[] names = asm.GetManifestResourceNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (names[i].EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase))
                        {
                            stream = asm.GetManifestResourceStream(names[i]);
                            break;
                        }
                    }
                }
                if (stream == null)
                {
                    return null;
                }
                using (stream)
                {
                    MemoryStream ms = new MemoryStream();
                    stream.CopyTo(ms);
                    ms.Position = 0;
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }

        public static ControlTemplate CreateRoundedButtonTemplate(
            Brush normalBg,
            Brush hoverBg,
            Brush pressedBg,
            Brush borderBrush,
            double cornerRadius,
            Brush disabledBg,
            Brush disabledFg)
        {
            ControlTemplate template = new ControlTemplate(typeof(Button));

            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "BtnBorder";
            border.SetValue(Border.BackgroundProperty, normalBg);
            border.SetValue(Border.BorderBrushProperty, borderBrush ?? Brushes.Transparent);
            border.SetValue(Border.BorderThicknessProperty, borderBrush != null ? new Thickness(1) : new Thickness(0));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            border.SetValue(Border.SnapsToDevicePixelsProperty, true);

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(presenter);

            template.VisualTree = border;

            Trigger hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "BtnBorder"));
            template.Triggers.Add(hoverTrigger);

            Trigger pressTrigger = new Trigger { Property = Button.IsPressedProperty, Value = true };
            pressTrigger.Setters.Add(new Setter(Border.BackgroundProperty, pressedBg, "BtnBorder"));
            template.Triggers.Add(pressTrigger);

            if (disabledBg != null)
            {
                Trigger disTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
                disTrigger.Setters.Add(new Setter(Border.BackgroundProperty, disabledBg, "BtnBorder"));
                if (disabledFg != null)
                {
                    disTrigger.Setters.Add(new Setter(Control.ForegroundProperty, disabledFg));
                }
                template.Triggers.Add(disTrigger);
            }

            return template;
        }

        public static Border BuildChip(string text)
        {
            Border chip = new Border
            {
                Background = CyanTintBg,
                BorderBrush = CyanTintBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 0)
            };
            chip.Child = new TextBlock
            {
                Text = text,
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = SkyAccent
            };
            return chip;
        }

        public static Border BuildDuApiBrandCard(Action onClick)
        {
            Border outer = new Border
            {
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Cursor = Cursors.Hand,
                ClipToBounds = true,
                SnapsToDevicePixels = true
            };

            StackPanel stack = new StackPanel();

            // Vivid top cyan-blue gradient accent line with matching top rounded corners
            Border topBar = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(11, 11, 0, 0),
                Background = BrandGradient
            };
            stack.Children.Add(topBar);

            StackPanel body = new StackPanel
            {
                Margin = new Thickness(16, 13, 16, 14)
            };

            // Tag row
            Grid tagRow = new Grid();
            tagRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tagRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tagRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border badge = new Border
            {
                Background = CyanTintBg,
                BorderBrush = CyanTintBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2)
            };
            badge.Child = new TextBlock
            {
                Text = "DUAPI.CC",
                FontFamily = MonoFont,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = CyanPrimary
            };
            Grid.SetColumn(badge, 0);
            tagRow.Children.Add(badge);

            TextBlock officialTag = new TextBlock
            {
                Text = "官方技术支持",
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(officialTag, 2);
            tagRow.Children.Add(officialTag);

            body.Children.Add(tagRow);

            body.Children.Add(new TextBlock
            {
                Text = BrandConfig.PromoTitle,
                FontFamily = UiFont,
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextPrimary,
                Margin = new Thickness(0, 10, 0, 8)
            });

            StackPanel chips = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 12)
            };
            chips.Children.Add(BuildChip("高并发"));
            chips.Children.Add(BuildChip("低延迟"));
            chips.Children.Add(BuildChip("稳定直连"));
            body.Children.Add(chips);

            // Bottom subtle CTA bar
            Border ctaStrip = new Border
            {
                Background = TileBg,
                BorderBrush = TileBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8)
            };
            Grid ctaGrid = new Grid();
            ctaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ctaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock ctaText = new TextBlock
            {
                Text = "前往控制台  duapi.cc",
                FontFamily = UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = SkyAccent,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(ctaText, 0);
            ctaGrid.Children.Add(ctaText);

            TextBlock arrowText = new TextBlock
            {
                Text = "↗",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = CyanPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(arrowText, 1);
            ctaGrid.Children.Add(arrowText);

            ctaStrip.Child = ctaGrid;
            body.Children.Add(ctaStrip);

            stack.Children.Add(body);
            outer.Child = stack;

            outer.MouseEnter += delegate
            {
                outer.BorderBrush = CyanTintBorder;
                ctaStrip.BorderBrush = CyanTintBorder;
                ctaStrip.Background = CyanTintBg;
            };
            outer.MouseLeave += delegate
            {
                outer.BorderBrush = CardBorder;
                ctaStrip.BorderBrush = TileBorder;
                ctaStrip.Background = TileBg;
            };
            outer.MouseLeftButtonUp += delegate
            {
                if (onClick != null)
                {
                    onClick();
                }
            };

            return outer;
        }
    }
}
