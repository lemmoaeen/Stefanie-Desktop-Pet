using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DesktopPetFriends
{
    public sealed class PetUserSettings
    {
        public bool Topmost;
        public bool AutoStart;
        public bool InteractionEnabled;
        public bool DoNotDisturb;
        public int InteractionCooldownSeconds = 24;
        public double Scale = 1.0;
        public double MinimumScale = 0.5;
        public double MaximumScale = 2.0;
        public int AnimationFrequencyPercent = 100;
        public bool ReduceMotion;
        public string SelectedAppearance;
        public string[] AppearanceValues;
        public string[] AppearanceLabels;
        public Func<Window, bool> AddMusicFiles;
        public Func<Window, bool> ChooseMusicFolder;
        public Func<string[]> ReadMusicDirectories;
        public Action<Window> CheckUpdates;
        public Action ViewLog;
        public bool ResetRequested;
    }

    public static class PetLog
    {
        private static readonly object SyncRoot = new object();
        private static string logPath;

        public static void Initialize(string applicationName)
        {
            lock (SyncRoot)
            {
                string local = Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData);
                string directory = Path.Combine(local, applicationName, "logs");
                Directory.CreateDirectory(directory);
                logPath = Path.Combine(directory, "pet.log");
                try
                {
                    FileInfo info = new FileInfo(logPath);
                    if (info.Exists && info.Length > 1024 * 1024)
                    {
                        string previous = Path.Combine(directory, "pet.previous.log");
                        if (File.Exists(previous))
                            File.Delete(previous);
                        File.Move(logPath, previous);
                    }
                }
                catch
                {
                }
            }
            Write("应用启动");
        }

        public static void Write(string message)
        {
            lock (SyncRoot)
            {
                if (string.IsNullOrWhiteSpace(logPath))
                    return;
                try
                {
                    File.AppendAllText(
                        logPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") +
                            "  " + message + Environment.NewLine,
                        new UTF8Encoding(false));
                }
                catch
                {
                }
            }
        }

        public static void WriteException(string context, Exception exception)
        {
            if (exception == null)
            {
                Write(context + "：未知异常");
                return;
            }
            Write(
                context + "：" + exception.GetType().FullName + " - " +
                exception.Message + Environment.NewLine + exception.StackTrace);
        }

        public static void Open()
        {
            lock (SyncRoot)
            {
                if (string.IsNullOrWhiteSpace(logPath))
                    return;
                try
                {
                    if (!File.Exists(logPath))
                        File.WriteAllText(logPath, "", new UTF8Encoding(false));
                    Process.Start(logPath);
                }
                catch
                {
                    try
                    {
                        Process.Start("explorer.exe", "/select,\"" + logPath + "\"");
                    }
                    catch
                    {
                    }
                }
            }
        }
    }

    public static class PetUpdateChecker
    {
        public static void OpenLatestRelease(Window owner, string repositoryUrl)
        {
            string url = repositoryUrl.TrimEnd('/') + "/releases/latest";
            PetLog.Write("检查更新：" + url);
            try
            {
                Process.Start(url);
            }
            catch (Exception ex)
            {
                PetLog.Write("无法打开更新页面：" + ex.Message);
                MessageBox.Show(
                    owner,
                    "无法打开更新页面。请稍后重试。",
                    "检查更新",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }

    public static class PetSettingsDialog
    {
        public static bool Show(
            Window owner,
            string applicationName,
            PetUserSettings settings,
            List<PetPresence> nearbyPets)
        {
            Window dialog = new Window();
            dialog.Title = applicationName + " 设置";
            dialog.Width = 500;
            dialog.Height = 690;
            dialog.MinWidth = 450;
            dialog.MinHeight = 560;
            dialog.ResizeMode = ResizeMode.CanResize;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.ShowInTaskbar = false;
            dialog.Owner = owner;
            dialog.Topmost = owner != null && owner.Topmost;
            dialog.Background = new SolidColorBrush(Color.FromRgb(255, 250, 252));

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition());
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel content = new StackPanel();
            content.Margin = new Thickness(26, 22, 26, 18);

            TextBlock heading = new TextBlock();
            heading.Text = applicationName + " 桌宠设置";
            heading.FontFamily = new FontFamily("Microsoft YaHei UI");
            heading.FontSize = 21;
            heading.FontWeight = FontWeights.SemiBold;
            heading.Foreground = new SolidColorBrush(Color.FromRgb(48, 39, 44));
            content.Children.Add(heading);

            TextBlock hint = new TextBlock();
            hint.Text = "设置保存后立即生效；恢复默认不会删除音乐文件。";
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 7, 0, 14);
            hint.FontFamily = new FontFamily("Microsoft YaHei UI");
            hint.Foreground = new SolidColorBrush(Color.FromRgb(105, 87, 96));
            content.Children.Add(hint);

            content.Children.Add(SectionHeading("常规"));
            CheckBox topmost = SettingCheckBox("始终置顶", settings.Topmost);
            CheckBox autoStart = SettingCheckBox("开机自启动", settings.AutoStart);
            CheckBox reduceMotion = SettingCheckBox(
                "减少动态效果（关闭非必要待机和位移动画）",
                settings.ReduceMotion);
            content.Children.Add(topmost);
            content.Children.Add(autoStart);
            content.Children.Add(reduceMotion);

            TextBlock scaleLabel = SettingLabel("");
            Slider scale = new Slider();
            scale.Minimum = settings.MinimumScale;
            scale.Maximum = settings.MaximumScale;
            scale.TickFrequency = 0.05;
            scale.IsSnapToTickEnabled = true;
            scale.Value = Math.Max(scale.Minimum, Math.Min(scale.Maximum, settings.Scale));
            scale.ValueChanged += delegate
            {
                scaleLabel.Text = "默认大小：" +
                    Math.Round(scale.Value * 100.0).ToString() + "%";
            };
            scaleLabel.Text = "默认大小：" +
                Math.Round(scale.Value * 100.0).ToString() + "%";
            content.Children.Add(scaleLabel);
            content.Children.Add(scale);

            ComboBox appearance = null;
            if (settings.AppearanceValues != null &&
                settings.AppearanceLabels != null &&
                settings.AppearanceValues.Length > 0 &&
                settings.AppearanceValues.Length == settings.AppearanceLabels.Length)
            {
                content.Children.Add(SettingLabel("默认形象"));
                appearance = new ComboBox();
                appearance.Margin = new Thickness(0, 3, 0, 8);
                appearance.MinHeight = 30;
                foreach (string label in settings.AppearanceLabels)
                    appearance.Items.Add(label);
                int selectedIndex = Array.IndexOf(
                    settings.AppearanceValues,
                    settings.SelectedAppearance);
                appearance.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
                content.Children.Add(appearance);
            }

            TextBlock frequencyLabel = SettingLabel("");
            Slider frequency = new Slider();
            frequency.Minimum = 50;
            frequency.Maximum = 180;
            frequency.TickFrequency = 10;
            frequency.IsSnapToTickEnabled = true;
            frequency.Value = Math.Max(50, Math.Min(180,
                settings.AnimationFrequencyPercent));
            frequency.ValueChanged += delegate
            {
                frequencyLabel.Text = "动画频率：" +
                    ((int)frequency.Value).ToString() + "%";
            };
            frequencyLabel.Text = "动画频率：" +
                ((int)frequency.Value).ToString() + "%";
            content.Children.Add(frequencyLabel);
            content.Children.Add(frequency);

            content.Children.Add(SectionHeading("桌宠互动"));
            CheckBox interaction = SettingCheckBox(
                "允许桌宠互动",
                settings.InteractionEnabled);
            CheckBox doNotDisturb = SettingCheckBox(
                "勿扰模式",
                settings.DoNotDisturb);
            content.Children.Add(interaction);
            content.Children.Add(doNotDisturb);

            TextBlock cooldownLabel = SettingLabel("");
            Slider cooldown = new Slider();
            cooldown.Minimum = 5;
            cooldown.Maximum = 120;
            cooldown.TickFrequency = 5;
            cooldown.IsSnapToTickEnabled = true;
            cooldown.Value = Math.Max(5, Math.Min(120,
                settings.InteractionCooldownSeconds));
            cooldown.ValueChanged += delegate
            {
                cooldownLabel.Text = "自动互动冷却：" +
                    ((int)cooldown.Value).ToString() + " 秒";
            };
            cooldownLabel.Text = "自动互动冷却：" +
                ((int)cooldown.Value).ToString() + " 秒";
            content.Children.Add(cooldownLabel);
            content.Children.Add(cooldown);

            if (settings.ReadMusicDirectories != null)
            {
                content.Children.Add(SectionHeading("音乐目录"));
                Border musicBorder = new Border();
                musicBorder.Padding = new Thickness(10, 7, 10, 7);
                musicBorder.Background = new SolidColorBrush(Color.FromRgb(248, 237, 242));
                musicBorder.CornerRadius = new CornerRadius(8);
                TextBlock musicText = new TextBlock();
                musicText.TextWrapping = TextWrapping.Wrap;
                musicText.FontFamily = new FontFamily("Microsoft YaHei UI");
                musicBorder.Child = musicText;
                Action refreshMusicText = delegate
                {
                    string[] paths = settings.ReadMusicDirectories();
                    musicText.Text = paths == null || paths.Length == 0
                        ? "尚未设置音乐目录"
                        : string.Join("\n", paths);
                };
                refreshMusicText();
                content.Children.Add(musicBorder);

                StackPanel musicButtons = HorizontalButtons();
                Button addFiles = SmallButton("添加音乐文件");
                addFiles.IsEnabled = settings.AddMusicFiles != null;
                addFiles.Click += delegate
                {
                    if (settings.AddMusicFiles != null &&
                        settings.AddMusicFiles(dialog))
                        refreshMusicText();
                };
                Button chooseFolder = SmallButton("选择音乐文件夹");
                chooseFolder.IsEnabled = settings.ChooseMusicFolder != null;
                chooseFolder.Click += delegate
                {
                    if (settings.ChooseMusicFolder != null &&
                        settings.ChooseMusicFolder(dialog))
                        refreshMusicText();
                };
                musicButtons.Children.Add(addFiles);
                musicButtons.Children.Add(chooseFolder);
                content.Children.Add(musicButtons);
            }

            content.Children.Add(SectionHeading("全屏在线桌宠"));
            Border nearbyBorder = new Border();
            nearbyBorder.MinHeight = 58;
            nearbyBorder.Padding = new Thickness(10, 7, 10, 7);
            nearbyBorder.Background = new SolidColorBrush(Color.FromRgb(248, 237, 242));
            nearbyBorder.CornerRadius = new CornerRadius(8);
            TextBlock nearbyText = new TextBlock();
            nearbyText.TextWrapping = TextWrapping.Wrap;
            nearbyText.FontFamily = new FontFamily("Microsoft YaHei UI");
            nearbyText.Foreground = new SolidColorBrush(Color.FromRgb(80, 65, 73));
            if (nearbyPets == null || nearbyPets.Count == 0)
            {
                nearbyText.Text = "当前桌面会话中暂无其他在线桌宠";
            }
            else
            {
                List<string> lines = new List<string>();
                foreach (PetPresence pet in nearbyPets)
                {
                    lines.Add(pet.CharacterName + " · " +
                        (string.IsNullOrWhiteSpace(pet.State) ? "neutral" : pet.State) +
                        (pet.DoNotDisturb ? " · 勿扰" : string.Empty));
                }
                nearbyText.Text = string.Join("\n", lines.ToArray());
            }
            nearbyBorder.Child = nearbyText;
            content.Children.Add(nearbyBorder);

            content.Children.Add(SectionHeading("维护"));
            StackPanel maintenanceButtons = HorizontalButtons();
            Button reset = SmallButton("恢复默认设置");
            Button update = SmallButton("检查更新");
            Button logs = SmallButton("查看日志");
            update.IsEnabled = settings.CheckUpdates != null;
            logs.IsEnabled = settings.ViewLog != null;
            reset.Click += delegate
            {
                MessageBoxResult result = MessageBox.Show(
                    dialog,
                    "恢复程序默认设置？音乐文件不会被删除。",
                    "恢复默认设置",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                    return;
                settings.ResetRequested = true;
                topmost.IsChecked = true;
                autoStart.IsChecked = true;
                interaction.IsChecked = true;
                doNotDisturb.IsChecked = false;
                reduceMotion.IsChecked = false;
                scale.Value = 1.0;
                frequency.Value = 100;
                cooldown.Value = 24;
                if (appearance != null)
                    appearance.SelectedIndex = 0;
            };
            update.Click += delegate
            {
                if (settings.CheckUpdates != null)
                    settings.CheckUpdates(dialog);
            };
            logs.Click += delegate
            {
                if (settings.ViewLog != null)
                    settings.ViewLog();
            };
            maintenanceButtons.Children.Add(reset);
            maintenanceButtons.Children.Add(update);
            maintenanceButtons.Children.Add(logs);
            content.Children.Add(maintenanceButtons);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.Content = content;
            Grid.SetRow(scroll, 0);
            layout.Children.Add(scroll);

            StackPanel buttons = HorizontalButtons();
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(26, 10, 26, 18);
            Button cancel = SmallButton("取消");
            Button save = SmallButton("保存设置");
            save.Foreground = Brushes.White;
            save.Background = new SolidColorBrush(Color.FromRgb(188, 72, 103));
            save.BorderThickness = new Thickness(0);
            cancel.Click += delegate { dialog.DialogResult = false; };
            save.Click += delegate
            {
                settings.Topmost = topmost.IsChecked == true;
                settings.AutoStart = autoStart.IsChecked == true;
                settings.InteractionEnabled = interaction.IsChecked == true;
                settings.DoNotDisturb = doNotDisturb.IsChecked == true;
                settings.ReduceMotion = reduceMotion.IsChecked == true;
                settings.InteractionCooldownSeconds = (int)cooldown.Value;
                settings.Scale = scale.Value;
                settings.AnimationFrequencyPercent = (int)frequency.Value;
                if (appearance != null && appearance.SelectedIndex >= 0)
                {
                    settings.SelectedAppearance =
                        settings.AppearanceValues[appearance.SelectedIndex];
                }
                dialog.DialogResult = true;
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            Grid.SetRow(buttons, 1);
            layout.Children.Add(buttons);

            dialog.Content = layout;
            return dialog.ShowDialog() == true;
        }

        private static TextBlock SectionHeading(string text)
        {
            TextBlock heading = SettingLabel(text);
            heading.FontWeight = FontWeights.SemiBold;
            heading.FontSize = 15;
            heading.Margin = new Thickness(0, 14, 0, 5);
            return heading;
        }

        private static TextBlock SettingLabel(string text)
        {
            TextBlock label = new TextBlock();
            label.Text = text;
            label.Margin = new Thickness(0, 8, 0, 3);
            label.FontFamily = new FontFamily("Microsoft YaHei UI");
            label.Foreground = new SolidColorBrush(Color.FromRgb(65, 52, 59));
            return label;
        }

        private static CheckBox SettingCheckBox(string text, bool isChecked)
        {
            CheckBox checkBox = new CheckBox();
            checkBox.Content = text;
            checkBox.IsChecked = isChecked;
            checkBox.Margin = new Thickness(0, 5, 0, 5);
            checkBox.FontFamily = new FontFamily("Microsoft YaHei UI");
            checkBox.FontSize = 14;
            return checkBox;
        }

        private static StackPanel HorizontalButtons()
        {
            StackPanel panel = new StackPanel();
            panel.Orientation = Orientation.Horizontal;
            panel.Margin = new Thickness(0, 9, 0, 0);
            return panel;
        }

        private static Button SmallButton(string text)
        {
            Button button = new Button();
            button.Content = text;
            button.MinWidth = 84;
            button.MinHeight = 30;
            button.Padding = new Thickness(11, 5, 11, 5);
            button.Margin = new Thickness(0, 0, 8, 0);
            return button;
        }
    }

    public sealed class PetTrayController : IDisposable
    {
        private readonly System.Windows.Forms.NotifyIcon notifyIcon;
        private readonly System.Windows.Forms.ToolStripMenuItem doNotDisturbItem;
        private readonly Func<bool> readDoNotDisturb;

        public PetTrayController(
            string applicationName,
            Func<bool> readDoNotDisturb,
            Action<bool> changeDoNotDisturb,
            Action showPet,
            Action showSettings,
            Action exit)
        {
            this.readDoNotDisturb = readDoNotDisturb;
            notifyIcon = new System.Windows.Forms.NotifyIcon();
            notifyIcon.Text = applicationName;
            try
            {
                notifyIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                    Process.GetCurrentProcess().MainModule.FileName);
            }
            catch
            {
                notifyIcon.Icon = System.Drawing.SystemIcons.Application;
            }

            System.Windows.Forms.ContextMenuStrip menu =
                new System.Windows.Forms.ContextMenuStrip();
            System.Windows.Forms.ToolStripMenuItem showItem =
                new System.Windows.Forms.ToolStripMenuItem("显示桌宠");
            showItem.Font = new System.Drawing.Font(
                showItem.Font,
                System.Drawing.FontStyle.Bold);
            showItem.Click += delegate { if (showPet != null) showPet(); };
            menu.Items.Add(showItem);

            System.Windows.Forms.ToolStripMenuItem settingsItem =
                new System.Windows.Forms.ToolStripMenuItem("设置…");
            settingsItem.Click += delegate { if (showSettings != null) showSettings(); };
            menu.Items.Add(settingsItem);

            doNotDisturbItem = new System.Windows.Forms.ToolStripMenuItem("勿扰模式");
            doNotDisturbItem.CheckOnClick = true;
            doNotDisturbItem.Click += delegate
            {
                if (changeDoNotDisturb != null)
                    changeDoNotDisturb(doNotDisturbItem.Checked);
            };
            menu.Items.Add(doNotDisturbItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            System.Windows.Forms.ToolStripMenuItem exitItem =
                new System.Windows.Forms.ToolStripMenuItem("退出程序");
            exitItem.Click += delegate { if (exit != null) exit(); };
            menu.Items.Add(exitItem);
            menu.Opening += delegate
            {
                doNotDisturbItem.Checked =
                    this.readDoNotDisturb != null && this.readDoNotDisturb();
            };

            notifyIcon.ContextMenuStrip = menu;
            notifyIcon.DoubleClick += delegate { if (showPet != null) showPet(); };
            notifyIcon.Visible = true;
        }

        public void Dispose()
        {
            notifyIcon.Visible = false;
            if (notifyIcon.ContextMenuStrip != null)
                notifyIcon.ContextMenuStrip.Dispose();
            notifyIcon.Dispose();
        }
    }
}
