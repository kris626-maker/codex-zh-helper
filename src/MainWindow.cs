using System;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DuApiCodexZh
{
    internal sealed class MainWindow : Window
    {
        private CodexInstallation _installation;
        private ProcessScanResult _lastScan;
        private bool _isBusy;
        private int _lastLoggedRunningCount = -1;
        private bool _hasLoggedInstall;
        private int _currentStage = 1; // 1=Detect, 2=Sync, 3=Verify, 4=Done

        private readonly DispatcherTimer _pollTimer;
        private readonly StringBuilder _plainLogBuffer = new StringBuilder();

        // Left Control Deck controls
        private Border _statusBadgeBorder;
        private Ellipse _statusBadgeDot;
        private TextBlock _statusBadgeText;
        private TextBlock _versionValueText;
        private TextBlock _sourceSubText;
        private TextBlock _processValueText;
        private TextBlock _processSubText;
        private TextBlock _actionHintText;

        private Button _primaryButton;
        private TextBlock _primaryButtonIcon;
        private TextBlock _primaryButtonText;
        private Button _selectPathButton;
        private Button _englishModeButton;

        // Right 3-Step Pipeline controls
        private Border[] _stepCircles = new Border[3];
        private TextBlock[] _stepCircleTexts = new TextBlock[3];
        private TextBlock[] _stepLabels = new TextBlock[3];
        private Border[] _stepConnectors = new Border[2];

        // Right Live Console controls
        private RichTextBox _logBox;
        private TextBlock _copyBtnText;

        public MainWindow()
        {
            Title = BrandConfig.WindowTitle;
            Width = 900;
            Height = 648;
            MinWidth = 780;
            MinHeight = 630;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = UiTheme.WindowBg;
            Foreground = UiTheme.TextPrimary;
            FontFamily = UiTheme.UiFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            ImageSource appIcon = UiTheme.LoadEmbeddedImage("AppIcon.png");
            if (appIcon != null)
            {
                Icon = appIcon;
            }
            UiTheme.EnableDarkTitleBar(this);

            Content = BuildRootLayout(appIcon);

            _pollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(2600)
            };
            _pollTimer.Tick += async delegate
            {
                await RefreshProcessStateAsync(false);
            };

            Loaded += async delegate
            {
                SetPipelineStage(1);
                AppendLog("DuApi · Codex 中文助手已就绪，正在扫描本地环境...", LogSeverity.Info);
                await DetectAndRefreshAsync();
                _pollTimer.Start();
            };

            Closed += delegate
            {
                _pollTimer.Stop();
            };
        }

        private UIElement BuildRootLayout(ImageSource appIcon)
        {
            Grid shell = new Grid();
            shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top nav bar
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Two-column body
            shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom status bar

            UIElement topBar = BuildTopNavBar(appIcon);
            Grid.SetRow(topBar, 0);
            shell.Children.Add(topBar);

            UIElement workspace = BuildWorkspace();
            Grid.SetRow(workspace, 1);
            shell.Children.Add(workspace);

            UIElement footer = BuildFooterBar();
            Grid.SetRow(footer, 2);
            shell.Children.Add(footer);

            return shell;
        }

        private UIElement BuildTopNavBar(ImageSource appIcon)
        {
            Border bar = new Border
            {
                Background = UiTheme.ChromeBg,
                BorderBrush = UiTheme.ChromeBorder,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(22, 12, 22, 12)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left brand identity
            StackPanel left = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (appIcon != null)
            {
                Image img = new Image
                {
                    Source = appIcon,
                    Width = 30,
                    Height = 30,
                    Margin = new Thickness(0, 0, 11, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                left.Children.Add(img);
            }

            left.Children.Add(new TextBlock
            {
                Text = BrandConfig.HeaderTitle,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            Border verPill = new Border
            {
                Background = UiTheme.CyanTintBg,
                BorderBrush = UiTheme.CyanTintBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            verPill.Child = new TextBlock
            {
                Text = BrandConfig.VersionLabel,
                FontFamily = UiTheme.MonoFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.CyanPrimary
            };
            left.Children.Add(verPill);

            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            // Right nav actions
            StackPanel right = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Button siteBtn = new Button
            {
                Content = "DuApi.cc 官网 ↗",
                Height = 30,
                Padding = new Thickness(12, 0, 12, 0),
                Foreground = UiTheme.SkyAccent,
                FontFamily = UiTheme.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 8, 0),
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.CyanTintBg,
                    UiTheme.MakeBrush("#13364D"),
                    UiTheme.TileBg,
                    UiTheme.CyanTintBorder,
                    7,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            siteBtn.Click += delegate { BrandConfig.OpenExternalUrl(BrandConfig.SponsorUrl); };
            right.Children.Add(siteBtn);

            Button aboutBtn = new Button
            {
                Content = "关于",
                Height = 30,
                Padding = new Thickness(12, 0, 12, 0),
                Foreground = UiTheme.TextSecondary,
                FontFamily = UiTheme.UiFont,
                FontSize = 12,
                Cursor = Cursors.Hand,
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.SubtleBtnBg,
                    UiTheme.SubtleBtnHover,
                    UiTheme.SubtleBtnPressed,
                    UiTheme.SubtleBtnBorder,
                    7,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            aboutBtn.Click += delegate
            {
                AboutWindow win = new AboutWindow(this);
                win.ShowDialog();
            };
            right.Children.Add(aboutBtn);

            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            bar.Child = grid;
            return bar;
        }

        private UIElement BuildWorkspace()
        {
            Grid ws = new Grid
            {
                Margin = new Thickness(22, 18, 22, 16)
            };
            ws.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(326) });
            ws.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            ws.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            UIElement leftCol = BuildLeftControlColumn();
            Grid.SetColumn(leftCol, 0);
            ws.Children.Add(leftCol);

            UIElement rightCol = BuildRightTelemetryColumn();
            Grid.SetColumn(rightCol, 2);
            ws.Children.Add(rightCol);

            return ws;
        }

        private UIElement BuildLeftControlColumn()
        {
            Grid col = new Grid();
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Card 1: Control Deck
            Border controlCard = new Border
            {
                Background = UiTheme.CardBg,
                BorderBrush = UiTheme.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 15, 18, 15)
            };

            Grid cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Title + Status pill
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2 telemetry stat tiles
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hint
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Flex spacer
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Primary CTA
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Secondary tools

            // Row 0: Section heading + Live status pill
            Grid headRow = new Grid();
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            headRow.Children.Add(new TextBlock
            {
                Text = "环境与启动控制",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            _statusBadgeBorder = new Border
            {
                Background = UiTheme.AmberTintBg,
                BorderBrush = UiTheme.AmberTintBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(9, 3, 10, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel badgeInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusBadgeDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = UiTheme.AmberAccent,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusBadgeText = new TextBlock
            {
                Text = "检测中",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.AmberAccent,
                VerticalAlignment = VerticalAlignment.Center
            };
            badgeInner.Children.Add(_statusBadgeDot);
            badgeInner.Children.Add(_statusBadgeText);
            _statusBadgeBorder.Child = badgeInner;

            Grid.SetColumn(_statusBadgeBorder, 1);
            headRow.Children.Add(_statusBadgeBorder);

            Grid.SetRow(headRow, 0);
            cardGrid.Children.Add(headRow);

            // Row 1: Two side-by-side telemetry stat tiles
            Grid tiles = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });

            Border verTile = BuildStatTile("Codex 版本", out _versionValueText, out _sourceSubText, "--", "正在识别");
            Grid.SetColumn(verTile, 0);
            tiles.Children.Add(verTile);

            Border procTile = BuildStatTile("活跃进程", out _processValueText, out _processSubText, "--", "等待扫描");
            Grid.SetColumn(procTile, 2);
            tiles.Children.Add(procTile);

            Grid.SetRow(tiles, 1);
            cardGrid.Children.Add(tiles);

            // Row 2: Action hint
            _actionHintText = new TextBlock
            {
                Text = "正在检测本地 Codex Desktop 安装目录与运行进程...",
                FontSize = 12,
                Foreground = UiTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 11, 0, 11)
            };
            Grid.SetRow(_actionHintText, 2);
            cardGrid.Children.Add(_actionHintText);

            // Row 4: Primary Gradient CTA Button
            StackPanel ctaInner = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _primaryButtonIcon = new TextBlock
            {
                Text = "▶",
                FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI"),
                FontSize = 13,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _primaryButtonText = new TextBlock
            {
                Text = "正在检测环境...",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            ctaInner.Children.Add(_primaryButtonIcon);
            ctaInner.Children.Add(_primaryButtonText);

            _primaryButton = new Button
            {
                Height = 44,
                Content = ctaInner,
                Foreground = Brushes.White,
                FontFamily = UiTheme.UiFont,
                Cursor = Cursors.Hand,
                IsEnabled = false,
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.BrandGradient,
                    UiTheme.BrandGradientHover,
                    UiTheme.BrandGradientPressed,
                    null,
                    9,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            _primaryButton.Click += async delegate
            {
                await OnPrimaryActionAsync();
            };
            Grid.SetRow(_primaryButton, 4);
            cardGrid.Children.Add(_primaryButton);

            // Row 5: Secondary quick action buttons (2 equal columns)
            Grid toolRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            toolRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            toolRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _selectPathButton = BuildSecondaryButton("指定程序路径");
            _selectPathButton.Click += async delegate
            {
                if (CodexLocator.HasPortableOverride())
                {
                    CodexLocator.ClearPortableOverride();
                    AppendLog("已恢复自动检测模式，正在重新识别 Codex Desktop...", LogSeverity.Info);
                    _hasLoggedInstall = false;
                    _lastLoggedRunningCount = -1;
                    await DetectAndRefreshAsync();
                }
                else
                {
                    await SelectPortablePathAsync();
                }
            };
            Grid.SetColumn(_selectPathButton, 0);
            toolRow.Children.Add(_selectPathButton);

            _englishModeButton = BuildSecondaryButton("英文原版启动");
            _englishModeButton.IsEnabled = false;
            _englishModeButton.Click += async delegate
            {
                await ExecuteLocalizationAsync("en-US", false);
            };
            Grid.SetColumn(_englishModeButton, 2);
            toolRow.Children.Add(_englishModeButton);

            Grid.SetRow(toolRow, 5);
            cardGrid.Children.Add(toolRow);

            controlCard.Child = cardGrid;
            Grid.SetRow(controlCard, 0);
            col.Children.Add(controlCard);

            // Card 2: DuApi.cc Brand Showcase Card
            Border brandCard = UiTheme.BuildDuApiBrandCard(delegate
            {
                BrandConfig.OpenExternalUrl(BrandConfig.SponsorUrl);
            });
            Grid.SetRow(brandCard, 2);
            col.Children.Add(brandCard);

            return col;
        }

        private Border BuildStatTile(string label, out TextBlock valueBlock, out TextBlock subBlock, string initialValue, string initialSub)
        {
            Border tile = new Border
            {
                Background = UiTheme.TileBg,
                BorderBrush = UiTheme.TileBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 10, 12, 10)
            };

            StackPanel stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11,
                Foreground = UiTheme.TextMuted
            });

            valueBlock = new TextBlock
            {
                Text = initialValue,
                FontFamily = UiTheme.MonoFont,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 5, 0, 2)
            };
            stack.Children.Add(valueBlock);

            subBlock = new TextBlock
            {
                Text = initialSub,
                FontSize = 11,
                Foreground = UiTheme.TextSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            stack.Children.Add(subBlock);

            tile.Child = stack;
            return tile;
        }

        private Button BuildSecondaryButton(string text)
        {
            return new Button
            {
                Content = text,
                Height = 34,
                Foreground = UiTheme.TextSecondary,
                FontFamily = UiTheme.UiFont,
                FontSize = 12,
                Cursor = Cursors.Hand,
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.SubtleBtnBg,
                    UiTheme.SubtleBtnHover,
                    UiTheme.SubtleBtnPressed,
                    UiTheme.SubtleBtnBorder,
                    8,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
        }

        private UIElement BuildRightTelemetryColumn()
        {
            Grid col = new Grid();
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3-step pipeline strip
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Live console

            UIElement pipeline = BuildPipelineCard();
            Grid.SetRow(pipeline, 0);
            col.Children.Add(pipeline);

            UIElement console = BuildConsoleCard();
            Grid.SetRow(console, 2);
            col.Children.Add(console);

            return col;
        }

        private UIElement BuildPipelineCard()
        {
            Border card = new Border
            {
                Background = UiTheme.CardBg,
                BorderBrush = UiTheme.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 13, 18, 13)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string[] titles = new string[] { "检测环境", "同步语言包", "汉化生效" };
            for (int i = 0; i < 3; i++)
            {
                StackPanel step = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };

                Border circle = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Background = UiTheme.TileBg,
                    BorderBrush = UiTheme.CardBorder,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                TextBlock num = new TextBlock
                {
                    Text = (i + 1).ToString(),
                    FontFamily = UiTheme.MonoFont,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = UiTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                circle.Child = num;

                TextBlock lbl = new TextBlock
                {
                    Text = titles[i],
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = UiTheme.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center
                };

                step.Children.Add(circle);
                step.Children.Add(lbl);

                _stepCircles[i] = circle;
                _stepCircleTexts[i] = num;
                _stepLabels[i] = lbl;

                Grid.SetColumn(step, i * 2);
                grid.Children.Add(step);

                if (i < 2)
                {
                    Border line = new Border
                    {
                        Height = 2,
                        CornerRadius = new CornerRadius(1),
                        Background = UiTheme.CardBorder,
                        Margin = new Thickness(12, 0, 12, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    _stepConnectors[i] = line;
                    Grid.SetColumn(line, i * 2 + 1);
                    grid.Children.Add(line);
                }
            }

            card.Child = grid;
            return card;
        }

        private UIElement BuildConsoleCard()
        {
            Border card = new Border
            {
                Background = UiTheme.ConsoleBg,
                BorderBrush = UiTheme.ConsoleBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                ClipToBounds = true
            };

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Console top header
            Border header = new Border
            {
                Background = UiTheme.ConsoleHeaderBg,
                BorderBrush = UiTheme.ConsoleBorder,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 10, 12, 10)
            };

            Grid hGrid = new Grid();
            hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftTitle = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            leftTitle.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = UiTheme.CyanPrimary,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            leftTitle.Children.Add(new TextBlock
            {
                Text = "实时运行动态",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = UiTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(leftTitle, 0);
            hGrid.Children.Add(leftTitle);

            StackPanel rightBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _copyBtnText = new TextBlock
            {
                Text = "复制日志",
                FontFamily = UiTheme.UiFont,
                FontSize = 11.5,
                Foreground = UiTheme.TextSecondary
            };
            Button copyBtn = new Button
            {
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                Content = _copyBtnText,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 6, 0),
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.SubtleBtnBg,
                    UiTheme.SubtleBtnHover,
                    UiTheme.SubtleBtnPressed,
                    UiTheme.SubtleBtnBorder,
                    6,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            copyBtn.Click += async delegate
            {
                try
                {
                    Clipboard.SetText(_plainLogBuffer.ToString());
                    _copyBtnText.Text = "已复制 ✓";
                    _copyBtnText.Foreground = UiTheme.LogSuccess;
                    await Task.Delay(1500);
                    _copyBtnText.Text = "复制日志";
                    _copyBtnText.Foreground = UiTheme.TextSecondary;
                }
                catch
                {
                }
            };
            rightBtns.Children.Add(copyBtn);

            Button clearBtn = new Button
            {
                Content = "清空",
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                Foreground = UiTheme.TextSecondary,
                FontFamily = UiTheme.UiFont,
                FontSize = 11.5,
                Cursor = Cursors.Hand,
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.SubtleBtnBg,
                    UiTheme.SubtleBtnHover,
                    UiTheme.SubtleBtnPressed,
                    UiTheme.SubtleBtnBorder,
                    6,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            clearBtn.Click += delegate
            {
                _plainLogBuffer.Clear();
                _logBox.Document.Blocks.Clear();
            };
            rightBtns.Children.Add(clearBtn);

            Grid.SetColumn(rightBtns, 1);
            hGrid.Children.Add(rightBtns);
            header.Child = hGrid;

            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            FlowDocument doc = new FlowDocument
            {
                PagePadding = new Thickness(16, 13, 12, 13),
                LineHeight = 22
            };
            _logBox = new RichTextBox(doc)
            {
                IsReadOnly = true,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = UiTheme.LogInfo,
                FontFamily = UiTheme.MonoFont,
                FontSize = 12.2,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                IsUndoEnabled = false
            };

            Grid.SetRow(_logBox, 1);
            grid.Children.Add(_logBox);

            card.Child = grid;
            return card;
        }

        private UIElement BuildFooterBar()
        {
            Border bar = new Border
            {
                Background = UiTheme.ChromeBg,
                BorderBrush = UiTheme.ChromeBorder,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 7, 22, 7)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new TextBlock
            {
                Text = "无损启动模式 · 不改动官方签名文件与安装包",
                FontSize = 11.5,
                Foreground = UiTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            });

            TextBlock link = new TextBlock
            {
                Text = "Powered by DuApi.cc · https://duapi.cc/",
                FontSize = 11.5,
                Foreground = UiTheme.TextSecondary,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            link.MouseEnter += delegate { link.Foreground = UiTheme.CyanPrimary; };
            link.MouseLeave += delegate { link.Foreground = UiTheme.TextSecondary; };
            link.MouseLeftButtonUp += delegate { BrandConfig.OpenExternalUrl(BrandConfig.SponsorUrl); };

            Grid.SetColumn(link, 1);
            grid.Children.Add(link);

            bar.Child = grid;
            return bar;
        }

        private void SetPipelineStage(int stage)
        {
            _currentStage = stage;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(delegate { SetPipelineStage(stage); }));
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                int idx = i + 1;
                if (stage > idx)
                {
                    _stepCircles[i].Background = UiTheme.EmeraldTintBg;
                    _stepCircles[i].BorderBrush = UiTheme.EmeraldAccent;
                    _stepCircles[i].Child = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M 1,4.5 L 3.8,7.3 L 9,1.5"),
                        Stroke = UiTheme.EmeraldAccent,
                        StrokeThickness = 1.8,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round,
                        Width = 10,
                        Height = 9,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    _stepLabels[i].Foreground = UiTheme.LogSuccess;
                }
                else if (stage == idx)
                {
                    _stepCircles[i].Background = UiTheme.CyanTintBg;
                    _stepCircles[i].BorderBrush = UiTheme.CyanPrimary;
                    _stepCircleTexts[i].Text = idx.ToString();
                    _stepCircleTexts[i].Foreground = UiTheme.CyanPrimary;
                    _stepCircles[i].Child = _stepCircleTexts[i];
                    _stepLabels[i].Foreground = UiTheme.TextPrimary;
                }
                else
                {
                    _stepCircles[i].Background = UiTheme.TileBg;
                    _stepCircles[i].BorderBrush = UiTheme.CardBorder;
                    _stepCircleTexts[i].Text = idx.ToString();
                    _stepCircleTexts[i].Foreground = UiTheme.TextMuted;
                    _stepCircles[i].Child = _stepCircleTexts[i];
                    _stepLabels[i].Foreground = UiTheme.TextMuted;
                }
            }

            for (int j = 0; j < 2; j++)
            {
                _stepConnectors[j].Background = (stage > j + 1) ? UiTheme.EmeraldAccent : UiTheme.CardBorder;
            }
        }

        private async Task DetectAndRefreshAsync()
        {
            SetBusy(true, "正在扫描本地 Codex Desktop 安装状态...");
            try
            {
                _installation = await CodexLocator.DetectAsync();
                if (_installation != null && _installation.IsValid)
                {
                    if (!_hasLoggedInstall)
                    {
                        AppendLog("已识别 " + _installation.Describe() + "。", LogSeverity.Success);
                        _hasLoggedInstall = true;
                    }
                    await RefreshProcessStateAsync(true);
                }
                else
                {
                    _lastScan = new ProcessScanResult();
                    AppendLog("未检测到 Codex Desktop，请从 Microsoft Store 安装或点击左侧「指定程序路径」。", LogSeverity.Warning);
                }
            }
            catch (Exception ex)
            {
                AppendLog("环境检测异常：" + ex.Message, LogSeverity.Error);
            }
            finally
            {
                SetBusy(false, null);
                UpdatePresentation();
            }
        }

        private async Task RefreshProcessStateAsync(bool logIfChanged)
        {
            if (_isBusy || _installation == null || !_installation.IsValid)
            {
                return;
            }

            ProcessScanResult scan = await Task.Run(delegate { return ProcessController.Scan(_installation); });
            _lastScan = scan;

            if (scan.RunningCount != _lastLoggedRunningCount)
            {
                if (scan.RunningCount > 0)
                {
                    AppendLog(string.Format("当前检测到 Codex 正在运行（{0} 个关联进程）。", scan.RunningCount), LogSeverity.Info);
                }
                else if (logIfChanged || _lastLoggedRunningCount > 0)
                {
                    AppendLog("当前没有运行中的 Codex 进程，可直接点击一键启动中文版。", LogSeverity.Info);
                }
                _lastLoggedRunningCount = scan.RunningCount;
            }

            UpdatePresentation();
        }

        private void UpdatePresentation()
        {
            if (_isBusy)
            {
                return;
            }

            _selectPathButton.Content = CodexLocator.HasPortableOverride() ? "恢复自动检测" : "指定程序路径";

            if (_installation == null || !_installation.IsValid)
            {
                SetStatusPill("未检测到", UiTheme.RoseAccent, UiTheme.RoseTintBg, UiTheme.RoseTintBorder);
                _versionValueText.Text = "未安装";
                _sourceSubText.Text = "Store / 便携版";
                _processValueText.Text = "0 个";
                _processValueText.Foreground = UiTheme.TextMuted;
                _processSubText.Text = "未发现进程";
                _actionHintText.Text = "未找到 Codex Desktop，请先安装 Microsoft Store 版或手动指定 Codex.exe / ChatGPT.exe。";
                _primaryButtonIcon.Text = "＋";
                _primaryButtonText.Text = "指定 Codex 主程序";
                _primaryButton.IsEnabled = true;
                _englishModeButton.IsEnabled = false;
                return;
            }

            string verText = string.IsNullOrWhiteSpace(_installation.Version) ? "已安装" : _installation.Version;
            _versionValueText.Text = verText;
            _sourceSubText.Text = _installation.IsStorePackage ? "Microsoft Store" : "便携版目录";

            int running = _lastScan != null ? _lastScan.RunningCount : 0;
            _processValueText.Text = running + " 个";
            _englishModeButton.IsEnabled = true;
            _primaryButton.IsEnabled = true;

            if (running > 0)
            {
                SetStatusPill("正在运行", UiTheme.SkyAccent, UiTheme.CyanTintBg, UiTheme.CyanTintBorder);
                _processValueText.Foreground = UiTheme.SkyAccent;
                _processSubText.Text = "运行中";
                _actionHintText.Text = "可一键安全关闭当前进程，并以简体中文界面和中文菜单重新启动。";
                _primaryButtonIcon.Text = "↻";
                _primaryButtonText.Text = "关闭并汉化重启";
            }
            else
            {
                SetStatusPill("已就绪", UiTheme.EmeraldAccent, UiTheme.EmeraldTintBg, UiTheme.EmeraldTintBorder);
                _processValueText.Foreground = UiTheme.EmeraldAccent;
                _processSubText.Text = "待启动";
                _actionHintText.Text = "Codex 已准备就绪，点击下方按钮即可直接以无损中文模式启动。";
                _primaryButtonIcon.Text = "▶";
                _primaryButtonText.Text = "一键中文启动";
            }

            if (_currentStage < 2)
            {
                SetPipelineStage(2);
            }
        }

        private void SetStatusPill(string label, Brush accent, Brush bg, Brush border)
        {
            _statusBadgeBorder.Background = bg;
            _statusBadgeBorder.BorderBrush = border;
            _statusBadgeDot.Fill = accent;
            _statusBadgeText.Text = label;
            _statusBadgeText.Foreground = accent;
        }

        private async Task OnPrimaryActionAsync()
        {
            if (_isBusy)
            {
                return;
            }
            if (_installation == null || !_installation.IsValid)
            {
                await SelectPortablePathAsync();
                return;
            }
            await ExecuteLocalizationAsync("zh-CN", false);
        }

        private async Task ExecuteLocalizationAsync(string locale, bool skipConfirm)
        {
            if (_installation == null || !_installation.IsValid)
            {
                AppendLog("未检测到 Codex Desktop，无法执行启动。", LogSeverity.Warning);
                return;
            }

            bool isZh = locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            ProcessScanResult liveScan = await Task.Run(delegate { return ProcessController.Scan(_installation); });
            _lastScan = liveScan;

            if (liveScan.RunningCount > 0 && !skipConfirm)
            {
                ConfirmDialog dlg = new ConfirmDialog(
                    this,
                    BrandConfig.WindowTitle,
                    isZh ? "确认关闭并汉化重启？" : "确认切回英文原版并重启？",
                    string.Format(
                        "检测到 Codex 当前有 {0} 个活跃进程。继续操作将关闭现有窗口，并以{1}模式重新拉起 Codex Desktop。",
                        liveScan.RunningCount,
                        isZh ? "简体中文" : "英文原版"),
                    isZh ? "立即汉化重启" : "切回英文重启");
                dlg.ShowDialog();
                if (!dlg.Confirmed)
                {
                    return;
                }
            }

            SetBusy(true, isZh ? "正在执行进程重启与中文语言包同步，请稍候..." : "正在以英文原版模式重新启动 Codex...");
            SetPipelineStage(2);

            try
            {
                if (liveScan.RunningCount > 0)
                {
                    ShutdownReport shutdown = await ProcessController.ShutdownAsync(_installation, DispatchLog);
                    if (!shutdown.Success)
                    {
                        AppendLog(shutdown.ErrorMessage, LogSeverity.Error);
                        return;
                    }
                    await Task.Delay(450);
                }

                LaunchOutcome outcome = await LocalizationEngine.LaunchLocalizedAsync(
                    _installation,
                    locale,
                    DispatchLog,
                    SetPipelineStage);

                if (!outcome.Launched && !string.IsNullOrWhiteSpace(outcome.ErrorMessage))
                {
                    AppendLog(outcome.ErrorMessage, LogSeverity.Error);
                }
                else if (outcome.Launched)
                {
                    _lastLoggedRunningCount = -1;
                }
            }
            catch (Exception ex)
            {
                AppendLog("执行过程发生异常：" + ex.Message, LogSeverity.Error);
                AppLogger.Write("ui.execute.exception " + ex);
            }
            finally
            {
                SetBusy(false, null);
                UpdatePresentation();
            }

            await RefreshProcessStateAsync(false);
        }

        private async Task SelectPortablePathAsync()
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Title = "选择 Codex Desktop 主程序 (Codex.exe / ChatGPT.exe)",
                Filter = "Codex Desktop 主程序|Codex.exe;ChatGPT.exe|可执行文件 (*.exe)|*.exe",
                CheckFileExists = true
            };

            bool? ok = dlg.ShowDialog(this);
            if (ok != true || string.IsNullOrWhiteSpace(dlg.FileName))
            {
                return;
            }

            try
            {
                CodexInstallation inst = CodexLocator.SelectPortableExecutable(dlg.FileName);
                _installation = inst;
                _hasLoggedInstall = true;
                _lastLoggedRunningCount = -1;
                AppendLog("已切换为手动路径：" + inst.Describe(), LogSeverity.Success);
                await RefreshProcessStateAsync(true);
            }
            catch (Exception ex)
            {
                AppendLog("指定程序路径失败：" + ex.Message, LogSeverity.Error);
            }
        }

        private void SetBusy(bool busy, string hint)
        {
            _isBusy = busy;
            _primaryButton.IsEnabled = !busy;
            _selectPathButton.IsEnabled = !busy;
            _englishModeButton.IsEnabled = !busy;

            if (busy)
            {
                SetStatusPill("处理中", UiTheme.AmberAccent, UiTheme.AmberTintBg, UiTheme.AmberTintBorder);
                if (!string.IsNullOrWhiteSpace(hint))
                {
                    _actionHintText.Text = hint;
                }
            }
        }

        private void DispatchLog(string message, LogSeverity severity)
        {
            if (Dispatcher.CheckAccess())
            {
                AppendLog(message, severity);
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    AppendLog(message, severity);
                }));
            }
        }

        private void AppendLog(string message, LogSeverity severity)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            string stamp = DateTime.Now.ToString("HH:mm:ss");
            _plainLogBuffer.AppendFormat("[{0}] {1}{2}", stamp, message, Environment.NewLine);

            Brush msgBrush = UiTheme.LogInfo;
            if (severity == LogSeverity.Success)
            {
                msgBrush = UiTheme.LogSuccess;
            }
            else if (severity == LogSeverity.Warning)
            {
                msgBrush = UiTheme.LogWarning;
            }
            else if (severity == LogSeverity.Error)
            {
                msgBrush = UiTheme.LogError;
            }

            Paragraph para = new Paragraph
            {
                Margin = new Thickness(0, 0, 0, 5)
            };
            para.Inlines.Add(new Run(stamp + "  ") { Foreground = UiTheme.TextMuted });
            para.Inlines.Add(new Run(message) { Foreground = msgBrush });

            _logBox.Document.Blocks.Add(para);
            _logBox.ScrollToEnd();
        }
    }
}
