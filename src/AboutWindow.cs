using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DuApiCodexZh
{
    internal sealed class AboutWindow : Window
    {
        public AboutWindow(Window owner)
        {
            Owner = owner;
            Title = "关于 " + BrandConfig.HeaderTitle;
            Width = 490;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = UiTheme.WindowBg;
            Foreground = UiTheme.TextPrimary;
            FontFamily = UiTheme.UiFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            ImageSource icon = UiTheme.LoadEmbeddedImage("AppIcon.png");
            if (icon != null)
            {
                Icon = icon;
            }
            UiTheme.EnableDarkTitleBar(this);

            StackPanel root = new StackPanel
            {
                Margin = new Thickness(24, 22, 24, 22)
            };

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (icon != null)
            {
                Image img = new Image
                {
                    Source = icon,
                    Width = 46,
                    Height = 46,
                    Margin = new Thickness(0, 0, 14, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                Grid.SetColumn(img, 0);
                header.Children.Add(img);
            }

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = string.Format("{0}  {1}", BrandConfig.HeaderTitle, BrandConfig.VersionLabel),
                FontSize = 17.5,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = BrandConfig.HeaderSubtitle,
                FontSize = 12,
                Foreground = UiTheme.TextSecondary,
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);
            root.Children.Add(header);

            Border infoCard = new Border
            {
                Background = UiTheme.CardBg,
                BorderBrush = UiTheme.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 13, 16, 13),
                Margin = new Thickness(0, 0, 0, 14)
            };
            infoCard.Child = new TextBlock
            {
                Text =
                    "核心特性说明：\n" +
                    "• 零文件侵入：不修改 Microsoft Store 官方安装包或数字签名\n" +
                    "• 双模式兼容：自动识别 Store 官方版，同时支持手动指定便携版\n" +
                    "• 全链路汉化：自动启用官方简体中文语言包并同步原生应用菜单\n" +
                    "• 代理兼容：本机调试端口自动绕过系统代理与 VPN 干扰",
                FontSize = 12.5,
                Foreground = UiTheme.TextSecondary,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap
            };
            root.Children.Add(infoCard);

            Border brandCard = UiTheme.BuildDuApiBrandCard(delegate
            {
                BrandConfig.OpenExternalUrl(BrandConfig.SponsorUrl);
            });
            brandCard.Margin = new Thickness(0, 0, 0, 18);
            root.Children.Add(brandCard);

            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button openLogBtn = new Button
            {
                Content = "打开本地日志目录",
                Height = 34,
                Padding = new Thickness(14, 0, 14, 0),
                Foreground = UiTheme.TextPrimary,
                FontFamily = UiTheme.UiFont,
                FontSize = 12.5,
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
            openLogBtn.Click += delegate
            {
                try { Process.Start("explorer.exe", BrandConfig.GetDataDirectory()); } catch { }
            };
            Grid.SetColumn(openLogBtn, 0);
            footer.Children.Add(openLogBtn);

            Button closeBtn = new Button
            {
                Content = "关闭",
                Width = 84,
                Height = 34,
                Foreground = Brushes.White,
                FontFamily = UiTheme.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.BrandGradient,
                    UiTheme.BrandGradientHover,
                    UiTheme.BrandGradientPressed,
                    null,
                    8,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            closeBtn.Click += delegate { Close(); };
            Grid.SetColumn(closeBtn, 2);
            footer.Children.Add(closeBtn);

            root.Children.Add(footer);
            Content = root;

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                }
            };
        }
    }
}
