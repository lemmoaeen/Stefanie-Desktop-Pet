using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Interop;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace KeyboardPet
{
    public sealed partial class PetWindow
    {
        public PetWindow()
        {
            Title = "Stefanie";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            SizeToContent = SizeToContent.Manual;
            LoadSettings();

            LoadFrames();
            AnalyzeCharacterPalette();
            LoadSingingMouthFrames();
            musicPlayer.Volume = 1.0;
            musicPlayer.MediaOpened += OnMusicOpened;
            musicPlayer.MediaEnded += OnMusicEnded;
            musicPlayer.MediaFailed += OnMusicFailed;
            musicRefreshTimer = new DispatcherTimer();
            musicRefreshTimer.Interval = TimeSpan.FromMilliseconds(850);
            musicRefreshTimer.Tick += delegate
            {
                musicRefreshTimer.Stop();
                RefreshMusicLibrary(true);
            };
            LoadMusicLibrary();
            ConfigureMusicLibraryWatchers();

            root = new Canvas();
            Content = root;

            lyricText = new TextBlock();
            lyricText.Foreground = new SolidColorBrush(Color.FromRgb(28, 28, 32));
            lyricText.FontFamily = new FontFamily("Microsoft YaHei UI");
            lyricText.FontWeight = FontWeights.SemiBold;
            lyricText.TextAlignment = TextAlignment.Center;
            lyricText.TextWrapping = TextWrapping.Wrap;

            sourceText = new TextBlock();
            sourceText.Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 108));
            sourceText.FontFamily = new FontFamily("Microsoft YaHei UI");
            sourceText.TextAlignment = TextAlignment.Right;
            sourceText.Margin = new Thickness(0, 3, 2, 0);

            StackPanel bubbleContent = new StackPanel();
            bubbleContent.VerticalAlignment = VerticalAlignment.Center;
            bubbleContent.Children.Add(lyricText);
            bubbleContent.Children.Add(sourceText);

            bubble = new Border();
            LinearGradientBrush bubbleBackground = new LinearGradientBrush();
            bubbleBackground.StartPoint = new Point(0.5, 0);
            bubbleBackground.EndPoint = new Point(0.5, 1);
            bubbleBackground.GradientStops.Add(
                new GradientStop(Color.FromRgb(255, 221, 234), 0));
            bubbleBackground.GradientStops.Add(
                new GradientStop(Color.FromRgb(255, 241, 247), 0.48));
            bubbleBackground.GradientStops.Add(
                new GradientStop(Color.FromRgb(255, 255, 255), 1));
            bubble.Background = bubbleBackground;
            bubble.BorderBrush = new SolidColorBrush(Color.FromRgb(45, 45, 50));
            bubble.BorderThickness = new Thickness(2);
            bubble.CornerRadius = new CornerRadius(14);
            bubble.Padding = new Thickness(12, 8, 12, 7);
            bubble.Child = bubbleContent;
            bubble.Visibility = Visibility.Collapsed;
            bubble.Cursor = Cursors.Hand;
            bubble.ToolTip = "点击播放这句歌词所属的歌曲";
            bubble.MouseEnter += delegate { bubble.Opacity = 0.94; };
            bubble.MouseLeave += delegate { bubble.Opacity = 1; };
            bubble.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
            };
            bubble.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                PlayCurrentLyricSong();
                e.Handled = true;
            };
            Panel.SetZIndex(bubble, 3);
            root.Children.Add(bubble);

            bubbleTail = new Polygon();
            bubbleTail.Fill = Brushes.White;
            bubbleTail.Stroke = new SolidColorBrush(Color.FromRgb(45, 45, 50));
            bubbleTail.StrokeThickness = 2;
            bubbleTail.Points = new PointCollection
            {
                new Point(0, 0), new Point(15, 0), new Point(8, 11)
            };
            bubbleTail.Visibility = Visibility.Collapsed;
            Panel.SetZIndex(bubbleTail, 2);
            root.Children.Add(bubbleTail);

            petImage = new Image();
            petImage.Source = frames[0];
            petImage.Stretch = Stretch.Fill;
            petImage.RenderTransformOrigin = new Point(0.5, 1.0);
            RenderOptions.SetBitmapScalingMode(petImage, BitmapScalingMode.HighQuality);

            actionScale = new ScaleTransform(1, 1);
            actionRotate = new RotateTransform(0);
            facingScale = new ScaleTransform(1, 1);
            dragScale = new ScaleTransform(1, 1);
            dragRotate = new RotateTransform(0);
            dragTranslate = new TranslateTransform(0, 0);
            actionTranslate = new TranslateTransform(0, 0);
            TransformGroup actionTransforms = new TransformGroup();
            actionTransforms.Children.Add(actionScale);
            actionTransforms.Children.Add(actionRotate);
            actionTransforms.Children.Add(facingScale);
            actionTransforms.Children.Add(dragScale);
            actionTransforms.Children.Add(dragRotate);
            actionTransforms.Children.Add(dragTranslate);
            actionTransforms.Children.Add(actionTranslate);
            petImage.RenderTransform = actionTransforms;
            root.Children.Add(petImage);

            playbackTrackText = new TextBlock();
            playbackTrackText.FontFamily = new FontFamily("Microsoft YaHei UI");
            playbackTrackText.FontWeight = FontWeights.SemiBold;
            playbackTrackText.Foreground = playbackIconBrush;
            playbackTrackText.Text = "尚未播放";
            playbackTrackText.TextTrimming = TextTrimming.CharacterEllipsis;
            playbackTrackText.TextAlignment = TextAlignment.Center;
            playbackTrackText.Opacity = 0.88;
            playbackTrackText.Margin = new Thickness(4, 0, 4, 2);

            playbackProgressSlider = new Slider();
            playbackProgressSlider.Minimum = 0;
            playbackProgressSlider.Maximum = 1;
            playbackProgressSlider.Value = 0;
            playbackProgressSlider.IsMoveToPointEnabled = true;
            playbackProgressSlider.IsEnabled = false;
            playbackProgressSlider.Foreground = playbackIconBrush;
            playbackProgressSlider.Background =
                new SolidColorBrush(Color.FromArgb(90, 255, 255, 255));
            playbackProgressSlider.Margin = new Thickness(9, 0, 9, 0);
            playbackProgressSlider.Template = PlaybackSliderTemplate();
            playbackProgressSlider.PreviewMouseLeftButtonDown += delegate
            {
                seekingPlayback = true;
            };
            playbackProgressSlider.ValueChanged += delegate
            {
                if (seekingPlayback &&
                    musicPlayer.NaturalDuration.HasTimeSpan)
                {
                    musicPlayer.Position =
                        TimeSpan.FromSeconds(playbackProgressSlider.Value);
                    UpdatePlaybackTimeText();
                }
            };
            playbackProgressSlider.PreviewMouseLeftButtonUp += delegate
            {
                if (musicPlayer.NaturalDuration.HasTimeSpan)
                    musicPlayer.Position =
                        TimeSpan.FromSeconds(playbackProgressSlider.Value);
                seekingPlayback = false;
                UpdatePlaybackTimeText();
            };

            playbackCurrentTimeText = new TextBlock();
            playbackCurrentTimeText.FontFamily = new FontFamily("Microsoft YaHei UI");
            playbackCurrentTimeText.Foreground = playbackIconBrush;
            playbackCurrentTimeText.Opacity = 0.72;
            playbackCurrentTimeText.Text = "0:00";
            playbackCurrentTimeText.VerticalAlignment = VerticalAlignment.Center;

            playbackTotalTimeText = new TextBlock();
            playbackTotalTimeText.FontFamily = new FontFamily("Microsoft YaHei UI");
            playbackTotalTimeText.Foreground = playbackIconBrush;
            playbackTotalTimeText.Opacity = 0.72;
            playbackTotalTimeText.Text = "0:00";
            playbackTotalTimeText.TextAlignment = TextAlignment.Right;
            playbackTotalTimeText.VerticalAlignment = VerticalAlignment.Center;

            overlayShuffleButton = PlaybackButton("shuffle", "随机播放：关闭");
            overlayShuffleButton.Click += delegate
            {
                shuffleEnabled = !shuffleEnabled;
                UpdatePlaybackControls();
            };
            overlayPreviousButton = PlaybackButton("previous", "上一首");
            overlayPreviousButton.Click += delegate { PlayPreviousTrack(); };
            overlayPlayPauseButton = PlaybackButton("pause", "暂停或继续");
            SetPrimaryButtonIcon(overlayPlayPauseButton, "pause");
            overlayPlayPauseButton.Click += delegate { TogglePlayPause(); };
            overlayNextButton = PlaybackButton("next", "下一首");
            overlayNextButton.Click += delegate { PlayNextTrack(); };
            overlayStopButton = PlaybackButton("stop", "停止");
            overlayStopButton.Click += delegate { StopMusic(); };
            overlayVolumeButton = PlaybackButton("volume", "静音");
            overlayVolumeButton.Click += delegate
            {
                musicMuted = !musicMuted;
                musicPlayer.IsMuted = musicMuted;
                UpdatePlaybackControls();
            };

            UniformGrid playbackButtons = new UniformGrid();
            playbackButtons.Rows = 1;
            playbackButtons.Columns = 6;
            playbackButtons.Children.Add(overlayShuffleButton);
            playbackButtons.Children.Add(overlayPreviousButton);
            playbackButtons.Children.Add(overlayPlayPauseButton);
            playbackButtons.Children.Add(overlayNextButton);
            playbackButtons.Children.Add(overlayStopButton);
            playbackButtons.Children.Add(overlayVolumeButton);

            Grid playbackTimeline = new Grid();
            playbackTimeline.ColumnDefinitions.Add(
                new ColumnDefinition { Width = GridLength.Auto });
            playbackTimeline.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            playbackTimeline.ColumnDefinitions.Add(
                new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(playbackCurrentTimeText, 0);
            Grid.SetColumn(playbackProgressSlider, 1);
            Grid.SetColumn(playbackTotalTimeText, 2);
            playbackTimeline.Children.Add(playbackCurrentTimeText);
            playbackTimeline.Children.Add(playbackProgressSlider);
            playbackTimeline.Children.Add(playbackTotalTimeText);

            StackPanel playbackContent = new StackPanel();
            playbackContent.Children.Add(playbackTrackText);
            playbackContent.Children.Add(playbackButtons);
            playbackContent.Children.Add(playbackTimeline);

            LinearGradientBrush playbackBackground = new LinearGradientBrush();
            playbackBackground.StartPoint = new Point(0, 0.5);
            playbackBackground.EndPoint = new Point(1, 0.5);
            playbackBackground.GradientStops.Add(
                new GradientStop(playbackPanelStartColor, 0));
            playbackBackground.GradientStops.Add(
                new GradientStop(playbackPanelEndColor, 1));

            playbackPanel = new Border();
            playbackPanel.Background = playbackBackground;
            playbackPanel.BorderBrush =
                new SolidColorBrush(Color.FromArgb(72, 255, 255, 255));
            playbackPanel.BorderThickness = new Thickness(1);
            playbackPanel.CornerRadius = new CornerRadius(13);
            playbackPanel.Padding = new Thickness(10);
            playbackPanel.Child = playbackContent;
            playbackPanel.Visibility = Visibility.Collapsed;
            playbackPanel.Opacity = 0;
            Panel.SetZIndex(playbackPanel, 4);
            root.Children.Add(playbackPanel);

            interactionBridge =
                new DesktopPetFriends.PetInteractionBridge("Stefanie", "Stefanie");
            BuildContextMenu();
            ResizePet(petScale);
            ApplySavedPosition();

            frameTimer = new DispatcherTimer();
            frameTimer.Interval = TimeSpan.FromMilliseconds(120);
            frameTimer.Tick += delegate
            {
                bool pauseIdle = runtimePausePolicy.ShouldPauseIdleAnimations();
                if (dragging)
                {
                    dragFrame = (dragFrame + 1) % 8;
                    petImage.Source = frames[8 + dragFrame];
                }
                else if (coordinatedRunning)
                {
                    if (DateTime.UtcNow >= coordinatedRunUntil)
                    {
                        coordinatedRunning = false;
                        coordinatedApproaching = false;
                        petImage.Source = frames[0];
                        ScheduleNextIdleAction();
                        ScheduleNextBlink();
                    }
                    else
                    {
                        int[] sequence = ActionSequences[coordinatedRunSequenceIndex];
                        petImage.Source = frames[sequence[actionFrame % sequence.Length]];
                        actionFrame++;
                    }
                }
                else if (singing)
                {
                    if (DateTime.UtcNow >= singingUntil)
                    {
                        singing = false;
                        EndSingingFeedback();
                        petImage.Source = frames[0];
                    }
                    else
                    {
                        petImage.Source = singingMouthFrames[SingingMouthPattern[singingFrame]];
                        singingFrame = (singingFrame + 1) % SingingMouthPattern.Length;
                    }
                }
                else if (pauseIdle)
                {
                    idleActionPlaying = false;
                    blinkPlaying = false;
                    petImage.Source = frames[0];
                    ScheduleNextIdleAction();
                    ScheduleNextBlink();
                }
                else if (idleActionPlaying)
                {
                    int[] sequence = ActionSequences[autoActionIndex];
                    petImage.Source = frames[sequence[actionFrame]];
                    actionFrame++;
                    if (actionFrame >= sequence.Length)
                    {
                        actionFrame = 0;
                        autoActionIndex = (autoActionIndex + 1) % ActionSequences.Length;
                        idleActionPlaying = false;
                        ScheduleNextIdleAction();
                        ScheduleNextBlink();
                    }
                }
                else if (blinkPlaying)
                {
                    petImage.Source = frames[BlinkSequence[blinkFrame]];
                    blinkFrame++;
                    if (blinkFrame >= BlinkSequence.Length)
                    {
                        blinkFrame = 0;
                        blinkPlaying = false;
                        ScheduleNextBlink();
                    }
                }
                else
                {
                    petImage.Source = frames[0];
                    if (!reduceMotion && DateTime.UtcNow >= nextIdleActionAt)
                    {
                        blinkPlaying = false;
                        idleActionPlaying = true;
                        actionFrame = 0;
                    }
                    else if (DateTime.UtcNow >= nextBlinkAt)
                    {
                        blinkPlaying = true;
                        blinkFrame = 0;
                    }
                }
            };
            ScheduleNextIdleAction();
            ScheduleNextBlink();
            frameTimer.Start();

            bubbleTimer = new DispatcherTimer();
            bubbleTimer.Interval = TimeSpan.FromMilliseconds(3600);
            bubbleTimer.Tick += delegate
            {
                bubbleTimer.Stop();
                bubble.Visibility = Visibility.Collapsed;
                bubbleTail.Visibility = Visibility.Collapsed;
            };

            playbackProgressTimer = new DispatcherTimer();
            playbackProgressTimer.Interval = TimeSpan.FromMilliseconds(250);
            playbackProgressTimer.Tick += delegate { UpdatePlaybackProgress(); };
            playbackProgressTimer.Start();

            hoverShowTimer = new DispatcherTimer();
            hoverShowTimer.Interval = TimeSpan.FromMilliseconds(600);
            hoverShowTimer.Tick += delegate
            {
                hoverShowTimer.Stop();
                if (pointerOverPet)
                    ShowPlaybackPanel();
            };

            hoverHideTimer = new DispatcherTimer();
            hoverHideTimer.Interval = TimeSpan.FromMilliseconds(450);
            hoverHideTimer.Tick += delegate
            {
                hoverHideTimer.Stop();
                if (!pointerOverPet && !pointerOverPlaybackPanel)
                    HidePlaybackPanel();
            };

            interactionTimer = new DispatcherTimer();
            interactionTimer.Interval = TimeSpan.FromMilliseconds(700);
            interactionTimer.Tick += delegate { UpdatePetInteraction(); };
            interactionTimer.Start();

            trayController = new DesktopPetFriends.PetTrayController(
                "Stefanie",
                delegate { return doNotDisturb; },
                delegate(bool enabled)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        doNotDisturb = enabled;
                        SaveSettings();
                        BuildContextMenu();
                    }));
                },
                delegate { Dispatcher.BeginInvoke(new Action(ActivateFromSecondaryInstance)); },
                delegate { Dispatcher.BeginInvoke(new Action(ShowSettingsWindow)); },
                delegate { Dispatcher.BeginInvoke(new Action(Close)); });

            petImage.MouseEnter += delegate
            {
                pointerOverPet = true;
                hoverHideTimer.Stop();
                if (playbackPanel.Visibility != Visibility.Visible)
                {
                    hoverShowTimer.Stop();
                    hoverShowTimer.Start();
                }
            };
            petImage.MouseLeave += delegate
            {
                pointerOverPet = false;
                hoverShowTimer.Stop();
                SchedulePlaybackPanelHide();
            };
            playbackPanel.MouseEnter += delegate
            {
                pointerOverPlaybackPanel = true;
                hoverHideTimer.Stop();
            };
            playbackPanel.MouseLeave += delegate
            {
                pointerOverPlaybackPanel = false;
                HidePlaybackPanelImmediately();
            };

            MouseLeftButtonDown += OnLeftButtonDown;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnLeftButtonUp;
            MouseWheel += OnMouseWheel;
            Loaded += delegate
            {
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                Dispatcher.BeginInvoke(
                    DispatcherPriority.ApplicationIdle,
                    new Action(ShowMusicSetupIfNeeded));
            };
            Closing += delegate
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                SaveSettings();
                musicRefreshTimer.Stop();
                DisposeMusicLibraryWatchers();
                interactionTimer.Stop();
                interactionBridge.Dispose();
                if (trayController != null)
                    trayController.Dispose();
                playbackProgressTimer.Stop();
                musicPlayer.Stop();
                musicPlayer.Close();
            };
        }

        private void UpdatePetInteraction()
        {
            if (!IsLoaded)
                return;

            interactionBridge.AutomaticInteractionsEnabled = !reduceMotion &&
                !runtimePausePolicy.ShouldPauseIdleAnimations();
            Rect bounds = GetVisiblePetBounds();
            interactionBridge.Update(
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                petInteractionEnabled,
                doNotDisturb,
                CurrentInteractionState(),
                interactionCooldownSeconds,
                !dragging && !singing && !coordinatedRunning &&
                    !idleActionPlaying && !blinkPlaying,
                HandlePetInteraction);
        }

        private Rect GetVisiblePetBounds()
        {
            double petLeft = Canvas.GetLeft(petImage);
            double petTop = Canvas.GetTop(petImage);
            if (double.IsNaN(petLeft))
                petLeft = 0.0;
            if (double.IsNaN(petTop))
                petTop = 0.0;
            double petWidth = petImage.ActualWidth > 0.0
                ? petImage.ActualWidth
                : FrameWidth * petScale;
            double petHeight = petImage.ActualHeight > 0.0
                ? petImage.ActualHeight
                : FrameHeight * petScale;
            return new Rect(Left + petLeft, Top + petTop, petWidth, petHeight);
        }

        private string CurrentInteractionState()
        {
            if (doNotDisturb)
                return "do-not-disturb";
            if (dragging)
                return "dragging";
            if (coordinatedRunning)
                return coordinatedApproaching ? "approaching" : "running-together";
            if (singing)
                return "singing";
            if (musicActive && !musicPaused)
                return "playing-music";
            if (idleActionPlaying)
                return "idle-action";
            if (blinkPlaying)
                return "blinking";
            return "neutral";
        }

        private void RequestPetInteraction(
            DesktopPetFriends.PetInteractionKind kind)
        {
            if (!petInteractionEnabled || doNotDisturb)
                return;
            Rect bounds = GetVisiblePetBounds();
            DesktopPetFriends.PetInteractionRequestResult result =
                interactionBridge.RequestNearestDetailed(
                kind,
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                petInteractionEnabled,
                doNotDisturb,
                CurrentInteractionState(),
                interactionCooldownSeconds,
                HandlePetInteraction);
            if (!result.Sent)
            {
                DesktopPetFriends.PetLog.Write(
                    "手动互动未发送：" + result.Status.ToString());
                MessageBox.Show(
                    this,
                    result.DisplayMessage,
                    "Stefanie 桌宠互动",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private void BuildContextMenu()
        {
            ContextMenu menu = new ContextMenu();
            menu.FontFamily = new FontFamily("Microsoft YaHei UI");

            MenuItem sizeMenu = new MenuItem();
            sizeMenu.Header = "调整大小";
            sizeMenu.Items.Add(SizeItem("小", 0.75));
            sizeMenu.Items.Add(SizeItem("中", 1.0));
            sizeMenu.Items.Add(SizeItem("大", 1.35));
            sizeMenu.Items.Add(SizeItem("超大", 1.7));

            MenuItem topmostItem = new MenuItem();
            topmostItem.Header = "始终置顶";
            topmostItem.IsCheckable = true;
            topmostItem.IsChecked = Topmost;
            topmostItem.Click += delegate
            {
                Topmost = topmostItem.IsChecked;
                SaveSettings();
            };

            MenuItem autoStartItem = new MenuItem();
            autoStartItem.Header = "开机自启动";
            autoStartItem.IsCheckable = true;
            autoStartItem.IsChecked = IsAutoStartEnabled();
            autoStartItem.Click += delegate
            {
                SetAutoStart(autoStartItem.IsChecked);
                SaveSettings();
            };

            MenuItem interactionMenu = new MenuItem();
            interactionMenu.Header = "桌宠互动";

            MenuItem interactionEnabledItem = new MenuItem();
            interactionEnabledItem.Header = "允许桌宠互动";
            interactionEnabledItem.IsCheckable = true;
            interactionEnabledItem.IsChecked = petInteractionEnabled;
            interactionEnabledItem.Click += delegate
            {
                petInteractionEnabled = interactionEnabledItem.IsChecked;
                SaveSettings();
            };
            interactionMenu.Items.Add(interactionEnabledItem);

            MenuItem doNotDisturbItem = new MenuItem();
            doNotDisturbItem.Header = "勿扰模式";
            doNotDisturbItem.IsCheckable = true;
            doNotDisturbItem.IsChecked = doNotDisturb;
            doNotDisturbItem.Click += delegate
            {
                doNotDisturb = doNotDisturbItem.IsChecked;
                SaveSettings();
            };
            interactionMenu.Items.Add(doNotDisturbItem);

            MenuItem requestMenu = new MenuItem();
            requestMenu.Header = "请求互动";
            requestMenu.IsEnabled = petInteractionEnabled && !doNotDisturb;
            AddInteractionRequestItem(
                requestMenu,
                "挥手",
                DesktopPetFriends.PetInteractionKind.Wave);
            AddInteractionRequestItem(
                requestMenu,
                "靠近",
                DesktopPetFriends.PetInteractionKind.Approach);
            AddInteractionRequestItem(
                requestMenu,
                "合照",
                DesktopPetFriends.PetInteractionKind.Photo);
            AddInteractionRequestItem(
                requestMenu,
                "一起跑动",
                DesktopPetFriends.PetInteractionKind.RunTogether);
            interactionMenu.Items.Add(requestMenu);

            Rect currentBounds = GetVisiblePetBounds();
            List<DesktopPetFriends.PetPresence> nearby = interactionBridge.DiscoverNearby(
                currentBounds.Left,
                currentBounds.Top,
                currentBounds.Width,
                currentBounds.Height,
                double.PositiveInfinity);
            MenuItem nearbyMenu = new MenuItem();
            nearbyMenu.Header = "全屏在线桌宠（" + nearby.Count.ToString() + "）";
            if (nearby.Count == 0)
            {
                MenuItem none = new MenuItem();
                none.Header = "暂未发现其他桌宠";
                none.IsEnabled = false;
                nearbyMenu.Items.Add(none);
            }
            else
            {
                foreach (DesktopPetFriends.PetPresence pet in nearby)
                {
                    MenuItem petItem = new MenuItem();
                    petItem.Header = pet.CharacterName + " · " + pet.State +
                        (pet.DoNotDisturb ? " · 勿扰" : string.Empty);
                    petItem.IsEnabled = false;
                    nearbyMenu.Items.Add(petItem);
                }
            }
            interactionMenu.Items.Add(nearbyMenu);

            MenuItem settingsItem = new MenuItem();
            settingsItem.Header = "设置…";
            settingsItem.Click += delegate { ShowSettingsWindow(); };

            MenuItem resetPositionItem = new MenuItem();
            resetPositionItem.Header = "重置位置";
            resetPositionItem.Click += delegate
            {
                ResetPosition();
                SaveSettings();
            };

            MenuItem exitItem = new MenuItem();
            exitItem.Header = "退出程序";
            exitItem.Click += delegate { Close(); };

            menu.Items.Add(sizeMenu);
            menu.Items.Add(topmostItem);
            menu.Items.Add(autoStartItem);
            menu.Items.Add(interactionMenu);
            menu.Items.Add(settingsItem);
            menu.Items.Add(resetPositionItem);
            menu.Items.Add(new Separator());
            BuildMusicMenu(menu);
            menu.Items.Add(new Separator());
            menu.Items.Add(exitItem);
            ContextMenu = menu;
        }

        private void AddInteractionRequestItem(
            MenuItem parent,
            string label,
            DesktopPetFriends.PetInteractionKind kind)
        {
            MenuItem item = new MenuItem();
            item.Header = label;
            item.Click += delegate { RequestPetInteraction(kind); };
            parent.Items.Add(item);
        }

        private void OnLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (playbackPanel.IsMouseOver)
                return;

            // Preserve the point currently shown on screen before cancelling an
            // approach/photo animation. Otherwise WPF restores the animation's
            // old base position and the pet jumps away from the captured cursor.
            double visibleLeft = Left;
            double visibleTop = Top;
            BeginAnimation(Window.LeftProperty, null);
            BeginAnimation(Window.TopProperty, null);
            Left = visibleLeft;
            Top = visibleTop;
            coordinatedRunning = false;
            coordinatedApproaching = false;
            dragging = false;
            dragWindowHandle = new WindowInteropHelper(this).Handle;
            NativeRect windowRectangle;
            if (!GetCursorPos(out mouseDownCursorPixels) ||
                dragWindowHandle == IntPtr.Zero ||
                !GetWindowRect(dragWindowHandle, out windowRectangle))
            {
                return;
            }
            lastDragPixels = mouseDownCursorPixels;
            grabOffsetPixelsX = mouseDownCursorPixels.X - windowRectangle.Left;
            grabOffsetPixelsY = mouseDownCursorPixels.Y - windowRectangle.Top;
            CaptureMouse();
            e.Handled = true;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || !IsMouseCaptured)
                return;

            NativePoint now;
            if (!GetCursorPos(out now))
                return;
            int deltaX = now.X - mouseDownCursorPixels.X;
            int deltaY = now.Y - mouseDownCursorPixels.Y;
            if (!dragging && (Math.Abs(deltaX) > 4 || Math.Abs(deltaY) > 4))
            {
                dragging = true;
                lastDragPixels = now;
                BeginDragAnimation();
            }

            if (dragging)
            {
                Vector movement = new Vector(
                    now.X - lastDragPixels.X,
                    now.Y - lastDragPixels.Y);
                DesktopPetFriends.PixelPoint target =
                    DesktopPetFriends.PetDragMath.TargetWindowPixels(
                        new DesktopPetFriends.PixelPoint(now.X, now.Y),
                        new DesktopPetFriends.PixelPoint(
                            grabOffsetPixelsX,
                            grabOffsetPixelsY));
                SetWindowPos(
                    dragWindowHandle,
                    IntPtr.Zero,
                    target.X,
                    target.Y,
                    0,
                    0,
                    0x0015);
                UpdateDragAnimation(movement);
                lastDragPixels = now;
            }
        }

        private void OnLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!IsMouseCaptured)
                return;
            if (IsMouseCaptured)
                ReleaseMouseCapture();
            bool wasDragging = dragging;
            dragging = false;
            if (wasDragging)
            {
                EndDragAnimation();
                Dispatcher.BeginInvoke(
                    DispatcherPriority.Background,
                    new Action(delegate
                    {
                        EnsureVisibleOnCurrentDisplays(false);
                        SaveSettings();
                    }));
            }
            else
            {
                ShowLyricBubble();
                StartSingingFeedback();
            }
            e.Handled = true;
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (playbackPanel.IsMouseOver)
                return;
            ResizePet(petScale + (e.Delta > 0 ? 0.1 : -0.1));
            SaveSettings();
            e.Handled = true;
        }

        public void ActivateFromSecondaryInstance()
        {
            EnsureVisibleOnCurrentDisplays(true);
            if (!IsVisible)
                Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;

            bool originalTopmost = Topmost;
            Topmost = true;
            Activate();
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                ShowWindow(handle, 9);
                SetForegroundWindow(handle);
            }

            if (!originalTopmost)
            {
                Dispatcher.BeginInvoke(
                    DispatcherPriority.ApplicationIdle,
                    new Action(delegate { Topmost = false; }));
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EnsureVisibleOnCurrentDisplays(true);
                SaveSettings();
            }));
        }

        private Point GetCursorPositionInDips()
        {
            NativePoint native;
            if (!GetCursorPos(out native))
                return new Point(Left, Top);

            Point cursor = new Point(native.X, native.Y);
            PresentationSource source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
                cursor = source.CompositionTarget.TransformFromDevice.Transform(cursor);
            return cursor;
        }
    }
}
