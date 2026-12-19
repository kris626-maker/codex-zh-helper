using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DuApiCodexZh
{
    internal sealed class ConfirmDialog : Window
    {
        public bool Confirmed { get; private set; }

        public ConfirmDialog(Window owner, string title, string heading, string message, string confirmLabel)
        {
            Owner = owner;
            Title = title;
            Width = 440;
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

            root.Children.Add(new TextBlock
            {
                Text = heading,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = UiTheme.TextPrimary,
                TextWrapping = TextWrapping.Wrap
            });

            root.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 13,
                Foreground = UiTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20,
                Margin = new Thickness(0, 10, 0, 22)
            });

            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button cancelBtn = new Button
            {
                Content = "取消",
                Width = 86,
                Height = 36,
                Foreground = UiTheme.TextPrimary,
                FontFamily = UiTheme.UiFont,
                FontSize = 13,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 10, 0),
                Template = UiTheme.CreateRoundedButtonTemplate(
                    UiTheme.SubtleBtnBg,
                    UiTheme.SubtleBtnHover,
                    UiTheme.SubtleBtnPressed,
                    UiTheme.SubtleBtnBorder,
                    8,
                    UiTheme.DisabledBg,
                    UiTheme.DisabledText)
            };
            cancelBtn.Click += delegate
            {
                Confirmed = false;
                DialogResult = false;
                Close();
            };

            Button okBtn = new Button
            {
                Content = confirmLabel,
                MinWidth = 112,
                Height = 36,
                Padding = new Thickness(16, 0, 16, 0),
                Foreground = Brushes.White,
                FontFamily = UiTheme.UiFont,
                FontSize = 13,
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
            okBtn.Click += delegate
            {
                Confirmed = true;
                DialogResult = true;
                Close();
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(okBtn);
            root.Children.Add(btnRow);

            Content = root;

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Confirmed = false;
                    Close();
                }
            };
        }
    }
}
