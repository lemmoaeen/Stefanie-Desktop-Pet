using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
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
    public sealed class PetWindow : Window
    {
        private const int FrameWidth = 192;
        private const int FrameHeight = 208;
        private const int SheetColumns = 8;
        private const int SheetRows = 11;
        private const string AutoStartValueName = "StefanieDesktopPet";
        private const string AutoStartRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegistryPath = @"Software\StefanieDesktopPet";
        private const string MusicLibraryPath = @"D:\BaiduNetdiskDownload\总";
        private static readonly string ImportedMusicPath = IOPath.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "Stefanie",
            "我的音乐");

        private readonly Canvas root;
        private readonly Image petImage;
        private readonly Border bubble;
        private readonly TextBlock lyricText;
        private readonly TextBlock sourceText;
        private readonly Polygon bubbleTail;
        private readonly Border playbackPanel;
        private readonly TextBlock playbackTrackText;
        private readonly TextBlock playbackCurrentTimeText;
        private readonly TextBlock playbackTotalTimeText;
        private readonly Slider playbackProgressSlider;
        private readonly Button overlayShuffleButton;
        private readonly Button overlayPreviousButton;
        private readonly Button overlayPlayPauseButton;
        private readonly Button overlayNextButton;
        private readonly Button overlayVolumeButton;
        private readonly Button overlayStopButton;
        private readonly ScaleTransform actionScale;
        private readonly RotateTransform actionRotate;
        private readonly TranslateTransform actionTranslate;
        private readonly ScaleTransform facingScale;
        private readonly ScaleTransform dragScale;
        private readonly RotateTransform dragRotate;
        private readonly TranslateTransform dragTranslate;
        private readonly DispatcherTimer frameTimer;
        private readonly DispatcherTimer bubbleTimer;
        private readonly DispatcherTimer playbackProgressTimer;
        private readonly DispatcherTimer hoverShowTimer;
        private readonly DispatcherTimer hoverHideTimer;
        private readonly MediaPlayer musicPlayer = new MediaPlayer();
        private readonly List<ImageSource> frames = new List<ImageSource>();
        private readonly List<ImageSource> singingMouthFrames = new List<ImageSource>();
        private readonly List<AlbumInfo> musicAlbums = new List<AlbumInfo>();
        private readonly Random random = new Random();
        private readonly SolidColorBrush playbackIconBrush =
            new SolidColorBrush(Color.FromRgb(246, 244, 247));
        private readonly SolidColorBrush playbackAccentBrush =
            new SolidColorBrush(Color.FromRgb(210, 65, 74));
        private Color playbackPanelStartColor = Color.FromRgb(22, 22, 48);
        private Color playbackPanelEndColor = Color.FromRgb(55, 30, 38);
        private MenuItem nowPlayingMenuItem;
        private MenuItem playPauseMenuItem;
        private MenuItem previousTrackMenuItem;
        private MenuItem nextTrackMenuItem;
        private MenuItem stopPlaybackMenuItem;
        private MenuItem currentTrackMenuItem;
        private AlbumInfo currentAlbum;
        private int currentTrackIndex = -1;
        private bool musicPaused;
        private bool musicActive;
        private bool shuffleEnabled;
        private bool musicMuted;
        private bool seekingPlayback;
        private bool pointerOverPet;
        private bool pointerOverPlaybackPanel;

        private double petScale = 1.0;
        private double savedLeft = double.NaN;
        private double savedTop = double.NaN;
        private int dragFrame;
        private int autoActionIndex;
        private int actionFrame;
        private int blinkFrame;
        private int singingFrame;
        private int lastLyricIndex = -1;
        private string currentLyricSongTitle;
        private bool blinkPlaying;
        private bool idleActionPlaying;
        private bool singing;
        private DateTime nextBlinkAt;
        private DateTime nextIdleActionAt;
        private DateTime singingUntil;
        private bool dragging;
        private Point mouseDownCursor;
        private Point lastDragScreen;
        private Vector grabOffset;

        private static readonly int[][] ActionSequences = new int[][]
        {
            Sequence(0, 6),
            Sequence(8, 8),
            Sequence(16, 8),
            Sequence(24, 4),
            Sequence(32, 5),
            Sequence(40, 8),
            Sequence(48, 6),
            Sequence(56, 6),
            Sequence(64, 6),
            Sequence(72, 8),
            Sequence(80, 8)
        };

        private static readonly int[] SingingMouthPattern = new int[]
        {
            0
        };

        private static readonly int[] BlinkSequence = new int[]
        {
            1, 2, 1, 0
        };

        private static readonly string[,] Lyrics = new string[,]
        {
            { "是否成人的世界背后总有残缺", "《天黑黑》" },
            { "我走在每天必须面对的分岔路", "《天黑黑》" },
            { "我怀念过去单纯美好的小幸福", "《天黑黑》" },
            { "爱总是让人哭，让人觉得不满足", "《天黑黑》" },
            { "下起雨，也要勇敢前进", "《天黑黑》" },
            { "我遇见谁，会有怎样的对白", "《遇见》" },
            { "我等的人，他在多远的未来", "《遇见》" },
            { "我听见风来自地铁和人海", "《遇见》" },
            { "我排着队，拿着爱的号码牌", "《遇见》" },
            { "我往前飞，飞过一片时间海", "《遇见》" },
            { "我遇见你，是最美丽的意外", "《遇见》" },
            { "我怀念的是无话不说", "《我怀念的》" },
            { "我怀念的是一起做梦", "《我怀念的》" },
            { "我怀念的是争吵以后，还是想要爱你的冲动", "《我怀念的》" },
            { "记得那片星空，最紧的右手，最暖的胸口", "《我怀念的》" },
            { "想问为什么，我不再是你的快乐", "《我怀念的》" },
            { "自尊常常将人拖着，把爱都走曲折", "《我怀念的》" },
            { "相信你只是怕伤害我，不是骗我，很爱过谁会舍得", "《开始懂了》" },
            { "原来人会变得温柔，是透彻的懂了", "《开始懂了》" },
            { "爱情是流动的，不由人的，何必激动着要理由", "《开始懂了》" },
            { "用心酸微笑去原谅了，也翻越了", "《开始懂了》" },
            { "但明天是自己的，开始懂了，快乐是选择", "《开始懂了》" },
            { "这样子单方面的守候，还能多久", "《我不难过》" },
            { "回忆很多，你的影子也会充满我生活", "《我不难过》" },
            { "别再说是你的错，爱到了尽头，是非对错就让它随风", "《我不难过》" },
            { "我不难过，这不算什么，只是为什么眼泪会流我也不懂", "《我不难过》" },
            { "松开你的手，离开你左右，我向前走，这会是我真正的解脱", "《我不难过》" },
            { "有一束光，那瞬间，是什么痛得刺眼", "《逆光》" },
            { "我逆着光，却看见，那是泪光，那力量", "《逆光》" },
            { "面对希望，逆着光，感觉爱存在的地方，一直就在我身旁", "《逆光》" },
            { "尚好的青春都是你，没有片刻不想你", "《尚好的青春》" },
            { "千万记得天涯有人在等待", "《尚好的青春》" },
            { "就算给你的爱，石沉大海，青春飞逝就再找不回来", "《尚好的青春》" },
            { "我们都要把自己照顾好，好到遗憾无法打扰", "《尚好的青春》" },
            { "你能体谅，我有雨天，偶尔胆怯，你都了解", "《雨天》" },
            { "牵手和分手来自同一双手，做回朋友，我却为何不懂挽留", "《雨天》" },
            { "站在十字路的交点，该怎么走，我却只想回头", "《雨天》" },
            { "风停了又吹，我忽然想起谁", "《同类》" },
            { "天亮了又黑，又过了好几岁", "《同类》" },
            { "世界有时候孤单的，很需要另一个同类", "《同类》" },
            { "我们用多一点点的辛苦，来交换多一点点的幸福", "《爱情证书》" },
            { "寂寞当然有一点，你不在我身边，总是特别想念你的脸", "《爱情证书》" },
            { "我也很想他，我们都一样，在他的身上，曾找到翅膀", "《我也很想他》" },
            { "而夏天还是那么短，思念却很长", "《我也很想他》" },
            { "第一天我存在，第一次呼吸畅快", "《第一天》" },
            { "爱是腾空的魔幻，第一天的纯真色彩，它总是永远那么灿烂", "《第一天》" },
            { "期待着一个幸运和一个冲击，多么奇妙的际遇", "《绿光》" },
            { "翻越过前面山顶和层层白云，绿光在哪里", "《绿光》" },
            { "爱是愚人的国度，不能自拔，不懂退出", "《愚人的国度》" },
            { "爱到执迷，不过一场自娱自乐的游戏", "《愚人的国度》" },
            { "道别是为延续回忆永恒的华丽", "《The Moment》" },
            { "这是最好的时刻，回忆里的温热。", "《The Moment》" },
            { "我会在沿海地带，等着潮汐更改，送你回来", "《我的爱》" },
            { "是我一直太懂事，任你自由的犯错", "《懂事》" },
            { "分手伤了谁，谁把它变味，我的眼泪写成了诗已无所谓", "《眼泪成诗》" },
            { "眼泪是自己的，却为别人而流", "《眼泪成诗》" },
            { "朋友都于心不忍，责备我愚蠢，但她们都回避我执着的眼神", "《隐形人》" },
            { "生命第一课是流泪，我学会呼吸和感觉", "《学会》" },
            { "我在你缺席了的黑夜，学会怕黑", "《学会》" },
            { "回忆轻易带走了时间，有些从前太执念", "《半句再见》" },
            { "为何不放，既是过往云烟，想要遗忘，怎么反复挂牵", "《半句再见》" },
            { "有时候爱是粉红的羽毛，谁捧着都有微笑的眼角", "《天使的指纹》" },
            { "所谓成熟，是学会承认，幸福有它的轮回", "《天使的指纹》" },
            { "看你穿越云端飞得很高，站在山上的我大声叫", "《风筝》" },
            { "我努力的想哭泣，却哭不出泪滴", "《安宁》" },
            { "爱是固执的，我只要在兵荒马乱中找到和平", "《和平》" },
            { "爱你很好，连风都知道，第一次心甘情愿不想逃", "《很好》" },
            { "我要的幸福，渐渐清楚", "《我要的幸福》" }
        };

        private sealed class AlbumInfo
        {
            public string Name;
            public bool IsImported;
            public readonly List<string> Tracks = new List<string>();
            public readonly List<MenuItem> TrackMenuItems = new List<MenuItem>();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr windowHandle);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr windowHandle, int command);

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
            LoadMusicLibrary();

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

            BuildContextMenu();
            ResizePet(petScale);
            ApplySavedPosition();

            frameTimer = new DispatcherTimer();
            frameTimer.Interval = TimeSpan.FromMilliseconds(120);
            frameTimer.Tick += delegate
            {
                if (dragging)
                {
                    dragFrame = (dragFrame + 1) % 8;
                    petImage.Source = frames[8 + dragFrame];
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
                    if (DateTime.UtcNow >= nextIdleActionAt)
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
            Closing += delegate
            {
                SaveSettings();
                playbackProgressTimer.Stop();
                musicPlayer.Stop();
                musicPlayer.Close();
            };
        }

        private void LoadFrames()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            Stream stream = assembly.GetManifestResourceStream("KeyboardPet.Spritesheet.png");
            if (stream == null)
                throw new InvalidOperationException("找不到内置角色精灵图。");

            BitmapImage sheet = new BitmapImage();
            sheet.BeginInit();
            sheet.CacheOption = BitmapCacheOption.OnLoad;
            sheet.StreamSource = stream;
            sheet.EndInit();
            sheet.Freeze();
            stream.Dispose();

            for (int row = 0; row < SheetRows; row++)
            {
                for (int column = 0; column < SheetColumns; column++)
                {
                    CroppedBitmap frame = new CroppedBitmap(
                        sheet,
                        new Int32Rect(column * FrameWidth, row * FrameHeight, FrameWidth, FrameHeight));
                    frame.Freeze();
                    frames.Add(frame);
                }
            }
        }

        private void AnalyzeCharacterPalette()
        {
            if (frames.Count == 0)
                return;

            BitmapSource source = frames[0] as BitmapSource;
            if (source == null)
                return;

            BitmapSource sample = source;
            if (source.Format != PixelFormats.Bgra32)
            {
                FormatConvertedBitmap converted = new FormatConvertedBitmap();
                converted.BeginInit();
                converted.Source = source;
                converted.DestinationFormat = PixelFormats.Bgra32;
                converted.EndInit();
                sample = converted;
            }

            int stride = sample.PixelWidth * 4;
            byte[] pixels = new byte[stride * sample.PixelHeight];
            sample.CopyPixels(pixels, stride, 0);

            long darkRed = 0;
            long darkGreen = 0;
            long darkBlue = 0;
            long darkCount = 0;
            long accentRed = 0;
            long accentGreen = 0;
            long accentBlue = 0;
            long accentCount = 0;

            for (int y = 0; y < sample.PixelHeight; y += 2)
            {
                for (int x = 0; x < sample.PixelWidth; x += 2)
                {
                    int offset = y * stride + x * 4;
                    byte blue = pixels[offset];
                    byte green = pixels[offset + 1];
                    byte red = pixels[offset + 2];
                    byte alpha = pixels[offset + 3];
                    if (alpha < 150)
                        continue;

                    int brightness = (red * 3 + green * 4 + blue) / 8;
                    if (brightness >= 18 && brightness <= 145)
                    {
                        darkRed += red;
                        darkGreen += green;
                        darkBlue += blue;
                        darkCount++;
                    }

                    if (red > 75 &&
                        red > green * 1.35 &&
                        red > blue * 1.2)
                    {
                        accentRed += red;
                        accentGreen += green;
                        accentBlue += blue;
                        accentCount++;
                    }
                }
            }

            Color dark = darkCount > 0
                ? Color.FromRgb(
                    (byte)(darkRed / darkCount),
                    (byte)(darkGreen / darkCount),
                    (byte)(darkBlue / darkCount))
                : Color.FromRgb(42, 31, 32);
            Color accent = accentCount > 0
                ? Color.FromRgb(
                    (byte)(accentRed / accentCount),
                    (byte)(accentGreen / accentCount),
                    (byte)(accentBlue / accentCount))
                : Color.FromRgb(186, 49, 48);

            playbackPanelStartColor = BlendColor(
                ScaleColor(dark, 0.52),
                Color.FromRgb(17, 18, 49),
                0.42);
            playbackPanelEndColor = BlendColor(
                ScaleColor(accent, 0.30),
                Color.FromRgb(45, 27, 36),
                0.38);
            playbackAccentBrush.Color = BlendColor(
                accent,
                Color.FromRgb(255, 125, 137),
                0.28);
        }

        private static Color ScaleColor(Color color, double factor)
        {
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, color.R * factor)),
                (byte)Math.Max(0, Math.Min(255, color.G * factor)),
                (byte)Math.Max(0, Math.Min(255, color.B * factor)));
        }

        private static Color BlendColor(Color first, Color second, double secondAmount)
        {
            double firstAmount = 1 - secondAmount;
            return Color.FromRgb(
                (byte)(first.R * firstAmount + second.R * secondAmount),
                (byte)(first.G * firstAmount + second.G * secondAmount),
                (byte)(first.B * firstAmount + second.B * secondAmount));
        }

        private void LoadSingingMouthFrames()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            Stream stream = assembly.GetManifestResourceStream("KeyboardPet.SingingMouth.png");
            if (stream == null)
                throw new InvalidOperationException("找不到内置歌唱嘴型动画。");

            BitmapImage sheet = new BitmapImage();
            sheet.BeginInit();
            sheet.CacheOption = BitmapCacheOption.OnLoad;
            sheet.StreamSource = stream;
            sheet.EndInit();
            sheet.Freeze();
            stream.Dispose();

            for (int column = 0; column < 2; column++)
            {
                CroppedBitmap frame = new CroppedBitmap(
                    sheet,
                    new Int32Rect(column * FrameWidth, 0, FrameWidth, FrameHeight));
                frame.Freeze();
                singingMouthFrames.Add(frame);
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

            MenuItem exitItem = new MenuItem();
            exitItem.Header = "退出程序";
            exitItem.Click += delegate { Close(); };

            menu.Items.Add(sizeMenu);
            menu.Items.Add(topmostItem);
            menu.Items.Add(autoStartItem);
            menu.Items.Add(new Separator());
            BuildMusicMenu(menu);
            menu.Items.Add(new Separator());
            menu.Items.Add(exitItem);
            ContextMenu = menu;
        }

        private void LoadMusicLibrary()
        {
            musicAlbums.Clear();
            if (Directory.Exists(MusicLibraryPath))
            {
                string[] albumDirectories;
                try
                {
                    albumDirectories = Directory.GetDirectories(MusicLibraryPath);
                    Array.Sort(albumDirectories, StringComparer.CurrentCultureIgnoreCase);
                }
                catch
                {
                    albumDirectories = new string[0];
                }

                foreach (string albumDirectory in albumDirectories)
                {
                    AlbumInfo album = new AlbumInfo();
                    album.Name = CleanAlbumName(IOPath.GetFileName(albumDirectory));
                    AddAudioFiles(album, albumDirectory, SearchOption.AllDirectories);
                    if (album.Tracks.Count > 0)
                        musicAlbums.Add(album);
                }

                AlbumInfo singles = new AlbumInfo();
                singles.Name = "单曲";
                AddAudioFiles(singles, MusicLibraryPath, SearchOption.TopDirectoryOnly);
                if (singles.Tracks.Count > 0)
                    musicAlbums.Add(singles);
            }

            AlbumInfo imported = new AlbumInfo();
            imported.Name = "我的音乐";
            imported.IsImported = true;
            AddAudioFiles(imported, ImportedMusicPath, SearchOption.AllDirectories);
            if (imported.Tracks.Count > 0)
                musicAlbums.Add(imported);
        }

        private void ImportMusicFiles()
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "添加音乐到 Stefanie";
            dialog.Multiselect = true;
            dialog.CheckFileExists = true;
            dialog.Filter =
                "音频文件|*.mp3;*.flac;*.wav;*.wma;*.m4a;*.aac;*.ogg|" +
                "所有文件|*.*";

            bool? result = dialog.ShowDialog(this);
            if (result != true || dialog.FileNames.Length == 0)
                return;

            int importedCount = 0;
            int skippedCount = 0;
            try
            {
                Directory.CreateDirectory(ImportedMusicPath);
            }
            catch (Exception error)
            {
                MessageBox.Show(
                    this,
                    "无法创建音乐文件夹：\n" + error.Message,
                    "Stefanie",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            foreach (string sourcePath in dialog.FileNames)
            {
                try
                {
                    if (!IsSupportedAudioFile(sourcePath))
                    {
                        skippedCount++;
                        continue;
                    }

                    string fileName = IOPath.GetFileName(sourcePath);
                    string originalDestination =
                        IOPath.Combine(ImportedMusicPath, fileName);
                    if (string.Equals(
                        IOPath.GetFullPath(sourcePath),
                        IOPath.GetFullPath(originalDestination),
                        StringComparison.OrdinalIgnoreCase))
                    {
                        skippedCount++;
                        continue;
                    }

                    string destinationPath = UniqueImportedMusicPath(fileName);
                    File.Copy(sourcePath, destinationPath, false);
                    importedCount++;
                }
                catch
                {
                    skippedCount++;
                }
            }

            LoadMusicLibrary();
            BuildContextMenu();

            string message = importedCount > 0
                ? "已添加 " + importedCount + " 首歌曲到“我的音乐”。"
                : "没有添加新的歌曲。";
            if (skippedCount > 0)
                message += "\n另有 " + skippedCount + " 个文件未导入。";
            message += "\n\n保存位置：\n" + ImportedMusicPath;

            MessageBox.Show(
                this,
                message,
                "Stefanie",
                MessageBoxButton.OK,
                importedCount > 0
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
        }

        private static string UniqueImportedMusicPath(string fileName)
        {
            string candidate = IOPath.Combine(ImportedMusicPath, fileName);
            if (!File.Exists(candidate))
                return candidate;

            string stem = IOPath.GetFileNameWithoutExtension(fileName);
            string extension = IOPath.GetExtension(fileName);
            int suffix = 2;
            do
            {
                candidate = IOPath.Combine(
                    ImportedMusicPath,
                    stem + " (" + suffix + ")" + extension);
                suffix++;
            }
            while (File.Exists(candidate));
            return candidate;
        }

        private static bool IsSupportedAudioFile(string file)
        {
            string extension = IOPath.GetExtension(file).ToLowerInvariant();
            return extension == ".mp3" ||
                extension == ".flac" ||
                extension == ".wav" ||
                extension == ".wma" ||
                extension == ".m4a" ||
                extension == ".aac" ||
                extension == ".ogg";
        }

        private static void AddAudioFiles(
            AlbumInfo album,
            string directory,
            SearchOption searchOption)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, "*", searchOption);
            }
            catch
            {
                return;
            }

            Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
            foreach (string file in files)
            {
                if (IsSupportedAudioFile(file))
                    album.Tracks.Add(file);
            }
        }

        private static string CleanAlbumName(string directoryName)
        {
            if (directoryName.StartsWith("No.13 作品 _ ", StringComparison.OrdinalIgnoreCase))
                return directoryName.Substring("No.13 作品 _ ".Length).Trim();

            int opening = directoryName.IndexOf('《');
            int closing = directoryName.IndexOf('》');
            if (opening >= 0 && closing > opening)
            {
                string title = directoryName.Substring(opening + 1, closing - opening - 1).Trim();
                string suffix = directoryName.Substring(closing + 1).Trim();
                if (suffix.Length > 0)
                    title += "（" + suffix + "）";
                return title;
            }

            string cleaned = directoryName;
            if (cleaned.StartsWith("孙燕姿 - ", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring("孙燕姿 - ".Length);
            return cleaned.Trim();
        }

        private void BuildMusicMenu(ContextMenu contextMenu)
        {
            MenuItem musicMenu = new MenuItem();
            musicMenu.Header = "歌曲 · 孙燕姿";

            MenuItem importedMusicMenu = new MenuItem();
            importedMusicMenu.Header = "我的音乐";

            MenuItem importMusicItem = new MenuItem();
            importMusicItem.Header = "添加本地音乐…";
            importMusicItem.Click += delegate { ImportMusicFiles(); };
            importedMusicMenu.Items.Add(importMusicItem);
            importedMusicMenu.Items.Add(new Separator());

            bool hasSingerAlbums = false;
            bool hasImportedTracks = false;
            foreach (AlbumInfo album in musicAlbums)
            {
                MenuItem albumMenu = null;
                if (!album.IsImported)
                {
                    albumMenu = new MenuItem();
                    albumMenu.Header = album.Name;
                    hasSingerAlbums = true;
                }

                album.TrackMenuItems.Clear();
                for (int index = 0; index < album.Tracks.Count; index++)
                {
                    int selectedIndex = index;
                    AlbumInfo selectedAlbum = album;
                    MenuItem trackMenu = new MenuItem();
                    trackMenu.Header =
                        IOPath.GetFileNameWithoutExtension(album.Tracks[index]);
                    trackMenu.IsCheckable = true;
                    trackMenu.Click += delegate
                    {
                        PlayTrack(selectedAlbum, selectedIndex);
                    };
                    album.TrackMenuItems.Add(trackMenu);

                    if (album.IsImported)
                    {
                        hasImportedTracks = true;
                        importedMusicMenu.Items.Add(trackMenu);
                    }
                    else
                    {
                        albumMenu.Items.Add(trackMenu);
                    }
                }

                if (!album.IsImported)
                    musicMenu.Items.Add(albumMenu);
            }

            if (!hasSingerAlbums)
            {
                MenuItem unavailable = new MenuItem();
                unavailable.Header = "未找到孙燕姿曲库";
                unavailable.IsEnabled = false;
                musicMenu.Items.Add(unavailable);
            }

            if (!hasImportedTracks)
            {
                MenuItem empty = new MenuItem();
                empty.Header = "尚未添加歌曲";
                empty.IsEnabled = false;
                importedMusicMenu.Items.Add(empty);
            }

            MenuItem playbackMenu = new MenuItem();
            playbackMenu.Header = "播放控制";

            nowPlayingMenuItem = new MenuItem();
            nowPlayingMenuItem.Header = "尚未播放";
            nowPlayingMenuItem.IsEnabled = false;

            previousTrackMenuItem = new MenuItem();
            previousTrackMenuItem.Header = "上一首";
            previousTrackMenuItem.Click += delegate { PlayPreviousTrack(); };

            playPauseMenuItem = new MenuItem();
            playPauseMenuItem.Header = "暂停";
            playPauseMenuItem.Click += delegate { TogglePlayPause(); };

            nextTrackMenuItem = new MenuItem();
            nextTrackMenuItem.Header = "下一首";
            nextTrackMenuItem.Click += delegate { PlayNextTrack(); };

            stopPlaybackMenuItem = new MenuItem();
            stopPlaybackMenuItem.Header = "停止";
            stopPlaybackMenuItem.Click += delegate { StopMusic(); };

            playbackMenu.Items.Add(nowPlayingMenuItem);
            playbackMenu.Items.Add(new Separator());
            playbackMenu.Items.Add(previousTrackMenuItem);
            playbackMenu.Items.Add(playPauseMenuItem);
            playbackMenu.Items.Add(nextTrackMenuItem);
            playbackMenu.Items.Add(stopPlaybackMenuItem);
            UpdatePlaybackControls();

            contextMenu.Items.Add(musicMenu);
            contextMenu.Items.Add(importedMusicMenu);
            contextMenu.Items.Add(playbackMenu);
        }

        private Button PlaybackButton(string iconName, string toolTip)
        {
            Button button = new Button();
            button.Content = PlaybackIcon(iconName);
            button.ToolTip = toolTip;
            button.Margin = new Thickness(2, 3, 2, 0);
            button.Padding = new Thickness(5, 4, 5, 4);
            button.MinHeight = 24;
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.Template = FlatIconButtonTemplate();
            button.MouseEnter += delegate { button.Opacity = 0.82; };
            button.MouseLeave += delegate { button.Opacity = 1; };
            button.PreviewMouseLeftButtonDown += delegate { button.Opacity = 0.62; };
            button.PreviewMouseLeftButtonUp += delegate { button.Opacity = 0.82; };
            return button;
        }

        private void SetPrimaryButtonIcon(Button button, string iconName)
        {
            Border capsule = new Border();
            capsule.Background = playbackAccentBrush;
            capsule.CornerRadius = new CornerRadius(18);
            capsule.Padding = new Thickness(14, 8, 14, 8);
            FrameworkElement icon = PlaybackIcon(iconName);
            capsule.Child = icon;
            if (!double.IsNaN(button.Width) &&
                !double.IsNaN(button.Height) &&
                button.Width > 0 &&
                button.Height > 0)
            {
                capsule.Width = button.Width;
                capsule.Height = button.Height;
                capsule.CornerRadius = new CornerRadius(button.Height / 2);
                capsule.Padding = new Thickness(
                    button.Width * 0.28,
                    button.Height * 0.22,
                    button.Width * 0.28,
                    button.Height * 0.22);
            }
            button.Content = capsule;
            button.Padding = new Thickness(0);
            button.Background = Brushes.Transparent;
        }

        private static ControlTemplate FlatIconButtonTemplate()
        {
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border =
                new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            border.SetBinding(
                Border.BackgroundProperty,
                new System.Windows.Data.Binding("Background")
                {
                    RelativeSource = new RelativeSource(
                        RelativeSourceMode.TemplatedParent)
                });

            FrameworkElementFactory presenter =
                new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(
                FrameworkElement.HorizontalAlignmentProperty,
                HorizontalAlignment.Center);
            presenter.SetValue(
                FrameworkElement.VerticalAlignmentProperty,
                VerticalAlignment.Center);
            presenter.SetBinding(
                ContentPresenter.ContentProperty,
                new System.Windows.Data.Binding("Content")
                {
                    RelativeSource = new RelativeSource(
                        RelativeSourceMode.TemplatedParent)
                });
            border.AppendChild(presenter);
            template.VisualTree = border;
            return template;
        }

        private static ControlTemplate PlaybackSliderTemplate()
        {
            const string xaml =
                "<ControlTemplate " +
                "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" " +
                "TargetType=\"{x:Type Slider}\">" +
                "<Grid Height=\"18\" VerticalAlignment=\"Center\">" +
                "<Track x:Name=\"PART_Track\" VerticalAlignment=\"Center\" Height=\"12\">" +
                "<Track.DecreaseRepeatButton>" +
                "<RepeatButton Command=\"{x:Static Slider.DecreaseLarge}\" IsTabStop=\"False\">" +
                "<RepeatButton.Template><ControlTemplate TargetType=\"{x:Type RepeatButton}\">" +
                "<Border Height=\"4\" Background=\"#FFFFFFFF\" CornerRadius=\"2\" VerticalAlignment=\"Center\"/>" +
                "</ControlTemplate></RepeatButton.Template>" +
                "</RepeatButton>" +
                "</Track.DecreaseRepeatButton>" +
                "<Track.Thumb>" +
                "<Thumb Width=\"11\" Height=\"11\">" +
                "<Thumb.Template><ControlTemplate TargetType=\"{x:Type Thumb}\">" +
                "<Ellipse Fill=\"#FFFFFFFF\" Stroke=\"#55FFFFFF\" StrokeThickness=\"1\"/>" +
                "</ControlTemplate></Thumb.Template>" +
                "</Thumb>" +
                "</Track.Thumb>" +
                "<Track.IncreaseRepeatButton>" +
                "<RepeatButton Command=\"{x:Static Slider.IncreaseLarge}\" IsTabStop=\"False\">" +
                "<RepeatButton.Template><ControlTemplate TargetType=\"{x:Type RepeatButton}\">" +
                "<Border Height=\"4\" Background=\"#667A7680\" CornerRadius=\"2\" VerticalAlignment=\"Center\"/>" +
                "</ControlTemplate></RepeatButton.Template>" +
                "</RepeatButton>" +
                "</Track.IncreaseRepeatButton>" +
                "</Track>" +
                "</Grid>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property=\"IsEnabled\" Value=\"False\">" +
                "<Setter Property=\"Opacity\" Value=\"0.45\"/>" +
                "</Trigger>" +
                "</ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            return (ControlTemplate)XamlReader.Parse(xaml);
        }

        private FrameworkElement PlaybackIcon(string iconName)
        {
            Brush brush = playbackIconBrush;
            Canvas drawing = new Canvas();
            drawing.Width = 24;
            drawing.Height = 24;

            if (iconName == "shuffle")
            {
                System.Windows.Shapes.Path upper = new System.Windows.Shapes.Path();
                upper.Stroke = brush;
                upper.StrokeThickness = 2.2;
                upper.StrokeStartLineCap = PenLineCap.Round;
                upper.StrokeEndLineCap = PenLineCap.Round;
                upper.Data = Geometry.Parse("M 3,7 L 6,7 C 10,7 13,17 18,17 L 20,17");
                drawing.Children.Add(upper);

                System.Windows.Shapes.Path lower = new System.Windows.Shapes.Path();
                lower.Stroke = brush;
                lower.StrokeThickness = 2.2;
                lower.StrokeStartLineCap = PenLineCap.Round;
                lower.StrokeEndLineCap = PenLineCap.Round;
                lower.Data = Geometry.Parse("M 3,17 L 6,17 C 10,17 13,7 18,7 L 20,7");
                drawing.Children.Add(lower);

                Polygon upperArrow = new Polygon();
                upperArrow.Fill = brush;
                upperArrow.Points = new PointCollection
                {
                    new Point(18, 4), new Point(23, 7), new Point(18, 10)
                };
                drawing.Children.Add(upperArrow);

                Polygon lowerArrow = new Polygon();
                lowerArrow.Fill = brush;
                lowerArrow.Points = new PointCollection
                {
                    new Point(18, 14), new Point(23, 17), new Point(18, 20)
                };
                drawing.Children.Add(lowerArrow);
            }
            else if (iconName == "play")
            {
                Polygon triangle = new Polygon();
                triangle.Fill = brush;
                triangle.Points = new PointCollection
                {
                    new Point(7, 4), new Point(19, 12), new Point(7, 20)
                };
                drawing.Children.Add(triangle);
            }
            else if (iconName == "pause")
            {
                Rectangle leftBar = new Rectangle();
                leftBar.Fill = brush;
                leftBar.Width = 5;
                leftBar.Height = 16;
                Canvas.SetLeft(leftBar, 6);
                Canvas.SetTop(leftBar, 4);
                drawing.Children.Add(leftBar);

                Rectangle rightBar = new Rectangle();
                rightBar.Fill = brush;
                rightBar.Width = 5;
                rightBar.Height = 16;
                Canvas.SetLeft(rightBar, 14);
                Canvas.SetTop(rightBar, 4);
                drawing.Children.Add(rightBar);
            }
            else if (iconName == "previous")
            {
                Rectangle bar = new Rectangle();
                bar.Fill = brush;
                bar.Width = 3;
                bar.Height = 16;
                Canvas.SetLeft(bar, 4);
                Canvas.SetTop(bar, 4);
                drawing.Children.Add(bar);

                Polygon triangle = new Polygon();
                triangle.Fill = brush;
                triangle.Points = new PointCollection
                {
                    new Point(19, 4), new Point(8, 12), new Point(19, 20)
                };
                drawing.Children.Add(triangle);
            }
            else if (iconName == "next")
            {
                Polygon triangle = new Polygon();
                triangle.Fill = brush;
                triangle.Points = new PointCollection
                {
                    new Point(5, 4), new Point(16, 12), new Point(5, 20)
                };
                drawing.Children.Add(triangle);

                Rectangle bar = new Rectangle();
                bar.Fill = brush;
                bar.Width = 3;
                bar.Height = 16;
                Canvas.SetLeft(bar, 17);
                Canvas.SetTop(bar, 4);
                drawing.Children.Add(bar);
            }
            else if (iconName == "volume" || iconName == "mute")
            {
                Polygon speaker = new Polygon();
                speaker.Fill = brush;
                speaker.Points = new PointCollection
                {
                    new Point(3, 9), new Point(8, 9), new Point(13, 5),
                    new Point(13, 19), new Point(8, 15), new Point(3, 15)
                };
                drawing.Children.Add(speaker);

                System.Windows.Shapes.Path wave = new System.Windows.Shapes.Path();
                wave.Stroke = brush;
                wave.StrokeThickness = 2;
                wave.StrokeStartLineCap = PenLineCap.Round;
                wave.StrokeEndLineCap = PenLineCap.Round;
                if (iconName == "volume")
                {
                    wave.Data = Geometry.Parse(
                        "M 16,9 C 18,11 18,13 16,15 M 19,6 C 23,10 23,14 19,18");
                }
                else
                {
                    wave.Data = Geometry.Parse("M 16,9 L 22,15 M 22,9 L 16,15");
                }
                drawing.Children.Add(wave);
            }
            else
            {
                Rectangle square = new Rectangle();
                square.Fill = brush;
                square.Width = 14;
                square.Height = 14;
                Canvas.SetLeft(square, 5);
                Canvas.SetTop(square, 5);
                drawing.Children.Add(square);
            }

            Viewbox viewbox = new Viewbox();
            viewbox.Stretch = Stretch.Uniform;
            viewbox.Child = drawing;
            return viewbox;
        }

        private void ShowPlaybackPanel()
        {
            hoverHideTimer.Stop();
            playbackPanel.Visibility = Visibility.Visible;
            playbackPanel.BeginAnimation(UIElement.OpacityProperty, null);
            DoubleAnimation fadeIn = new DoubleAnimation(
                playbackPanel.Opacity,
                1,
                TimeSpan.FromMilliseconds(180));
            fadeIn.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            playbackPanel.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        }

        private void HidePlaybackPanel()
        {
            playbackPanel.BeginAnimation(UIElement.OpacityProperty, null);
            DoubleAnimation fadeOut = new DoubleAnimation(
                playbackPanel.Opacity,
                0,
                TimeSpan.FromMilliseconds(150));
            fadeOut.Completed += delegate
            {
                if (!pointerOverPet && !pointerOverPlaybackPanel)
                    playbackPanel.Visibility = Visibility.Collapsed;
            };
            playbackPanel.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }

        private void HidePlaybackPanelImmediately()
        {
            hoverHideTimer.Stop();
            playbackPanel.BeginAnimation(UIElement.OpacityProperty, null);
            playbackPanel.Opacity = 0;
            playbackPanel.Visibility = Visibility.Collapsed;
        }

        private void SchedulePlaybackPanelHide()
        {
            hoverHideTimer.Stop();
            hoverHideTimer.Start();
        }

        private void OnMusicOpened(object sender, EventArgs e)
        {
            if (musicPlayer.NaturalDuration.HasTimeSpan)
            {
                playbackProgressSlider.Maximum =
                    Math.Max(1, musicPlayer.NaturalDuration.TimeSpan.TotalSeconds);
                playbackProgressSlider.IsEnabled = true;
            }
            UpdatePlaybackProgress();
        }

        private void UpdatePlaybackProgress()
        {
            if (!musicActive || !musicPlayer.NaturalDuration.HasTimeSpan)
            {
                if (!musicActive)
                {
                    playbackProgressSlider.IsEnabled = false;
                    playbackProgressSlider.Value = 0;
                }
                UpdatePlaybackTimeText();
                return;
            }

            if (!seekingPlayback)
            {
                playbackProgressSlider.Maximum =
                    Math.Max(1, musicPlayer.NaturalDuration.TimeSpan.TotalSeconds);
                playbackProgressSlider.Value = Math.Max(
                    0,
                    Math.Min(
                        playbackProgressSlider.Maximum,
                        musicPlayer.Position.TotalSeconds));
            }
            playbackProgressSlider.IsEnabled = true;
            UpdatePlaybackTimeText();
        }

        private void UpdatePlaybackTimeText()
        {
            TimeSpan current = musicActive
                ? TimeSpan.FromSeconds(playbackProgressSlider.Value)
                : TimeSpan.Zero;
            TimeSpan total = musicPlayer.NaturalDuration.HasTimeSpan
                ? musicPlayer.NaturalDuration.TimeSpan
                : TimeSpan.Zero;
            playbackCurrentTimeText.Text = FormatPlaybackTime(current);
            playbackTotalTimeText.Text = FormatPlaybackTime(total);
        }

        private static string FormatPlaybackTime(TimeSpan time)
        {
            if (time.TotalHours >= 1)
                return time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture);
            return time.ToString(@"m\:ss", CultureInfo.InvariantCulture);
        }

        private void PlayTrack(AlbumInfo album, int trackIndex)
        {
            if (album == null || trackIndex < 0 || trackIndex >= album.Tracks.Count)
                return;

            currentAlbum = album;
            currentTrackIndex = trackIndex;
            musicPaused = false;
            musicActive = true;

            if (currentTrackMenuItem != null)
                currentTrackMenuItem.IsChecked = false;
            if (trackIndex < album.TrackMenuItems.Count)
            {
                currentTrackMenuItem = album.TrackMenuItems[trackIndex];
                currentTrackMenuItem.IsChecked = true;
            }

            string trackPath = album.Tracks[trackIndex];
            musicPlayer.Stop();
            musicPlayer.Close();
            musicPlayer.Open(new Uri(trackPath, UriKind.Absolute));
            musicPlayer.Play();

            nowPlayingMenuItem.Header =
                "正在播放：" + ShortMenuText(IOPath.GetFileNameWithoutExtension(trackPath), 34);
            playbackTrackText.Text =
                album.Name + " · " + IOPath.GetFileNameWithoutExtension(trackPath);
            playbackProgressSlider.Value = 0;
            playbackProgressSlider.IsEnabled = false;
            playbackCurrentTimeText.Text = "0:00";
            playbackTotalTimeText.Text = "0:00";
            UpdatePlaybackControls();
        }

        private void OnMusicEnded(object sender, EventArgs e)
        {
            PlayNextTrack();
        }

        private void OnMusicFailed(object sender, ExceptionEventArgs e)
        {
            if (nowPlayingMenuItem != null && currentAlbum != null && currentTrackIndex >= 0)
            {
                nowPlayingMenuItem.Header =
                    "无法播放，已跳过：" +
                    ShortMenuText(
                        IOPath.GetFileNameWithoutExtension(
                            currentAlbum.Tracks[currentTrackIndex]),
                        26);
            }
            Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(delegate { PlayNextTrack(); }));
        }

        private void PlayNextTrack()
        {
            if (currentAlbum == null)
                return;

            int nextIndex;
            if (shuffleEnabled && currentAlbum.Tracks.Count > 1)
            {
                do
                {
                    nextIndex = random.Next(currentAlbum.Tracks.Count);
                }
                while (nextIndex == currentTrackIndex);
            }
            else
            {
                nextIndex = currentTrackIndex + 1;
            }
            if (nextIndex < currentAlbum.Tracks.Count)
            {
                PlayTrack(currentAlbum, nextIndex);
            }
            else
            {
                musicPlayer.Stop();
                musicPaused = false;
                musicActive = false;
                if (currentTrackMenuItem != null)
                    currentTrackMenuItem.IsChecked = false;
                currentTrackMenuItem = null;
                nowPlayingMenuItem.Header = "专辑播放完毕：" + currentAlbum.Name;
                playbackTrackText.Text = "专辑播放完毕 · " + currentAlbum.Name;
                UpdatePlaybackControls();
            }
        }

        private void PlayPreviousTrack()
        {
            if (currentAlbum == null)
                return;
            int previousIndex = Math.Max(0, currentTrackIndex - 1);
            PlayTrack(currentAlbum, previousIndex);
        }

        private void TogglePlayPause()
        {
            if (currentAlbum == null || currentTrackIndex < 0)
                return;

            if (musicPaused)
            {
                musicPlayer.Play();
                musicPaused = false;
            }
            else
            {
                musicPlayer.Pause();
                musicPaused = true;
            }
            UpdatePlaybackControls();
        }

        private void StopMusic()
        {
            musicPlayer.Stop();
            musicPaused = false;
            musicActive = false;
            if (currentTrackMenuItem != null)
                currentTrackMenuItem.IsChecked = false;
            currentTrackMenuItem = null;
            currentAlbum = null;
            currentTrackIndex = -1;
            nowPlayingMenuItem.Header = "已停止";
            playbackTrackText.Text = "已停止";
            playbackProgressSlider.Value = 0;
            playbackProgressSlider.IsEnabled = false;
            playbackCurrentTimeText.Text = "0:00";
            playbackTotalTimeText.Text = "0:00";
            UpdatePlaybackControls();
        }

        private void UpdatePlaybackControls()
        {
            bool hasTrack =
                musicActive && currentAlbum != null && currentTrackIndex >= 0;
            if (previousTrackMenuItem != null)
                previousTrackMenuItem.IsEnabled = hasTrack && currentTrackIndex > 0;
            if (playPauseMenuItem != null)
            {
                playPauseMenuItem.IsEnabled = hasTrack;
                playPauseMenuItem.Header = musicPaused ? "继续播放" : "暂停";
            }
            if (nextTrackMenuItem != null)
            {
                nextTrackMenuItem.IsEnabled =
                    hasTrack &&
                    ((shuffleEnabled && currentAlbum.Tracks.Count > 1) ||
                     currentTrackIndex + 1 < currentAlbum.Tracks.Count);
            }
            if (stopPlaybackMenuItem != null)
                stopPlaybackMenuItem.IsEnabled = hasTrack;

            if (overlayShuffleButton != null)
            {
                overlayShuffleButton.ToolTip =
                    shuffleEnabled ? "随机播放：开启" : "随机播放：关闭";
                overlayShuffleButton.Background = shuffleEnabled
                    ? new SolidColorBrush(Color.FromArgb(
                        88,
                        playbackAccentBrush.Color.R,
                        playbackAccentBrush.Color.G,
                        playbackAccentBrush.Color.B))
                    : Brushes.Transparent;
            }
            if (overlayPreviousButton != null)
                overlayPreviousButton.IsEnabled = hasTrack && currentTrackIndex > 0;
            if (overlayPlayPauseButton != null)
            {
                overlayPlayPauseButton.IsEnabled = hasTrack;
                SetPrimaryButtonIcon(
                    overlayPlayPauseButton,
                    musicPaused ? "play" : "pause");
                overlayPlayPauseButton.ToolTip =
                    musicPaused ? "继续播放" : "暂停";
            }
            if (overlayNextButton != null)
            {
                overlayNextButton.IsEnabled =
                    hasTrack &&
                    ((shuffleEnabled && currentAlbum.Tracks.Count > 1) ||
                     currentTrackIndex + 1 < currentAlbum.Tracks.Count);
            }
            if (overlayStopButton != null)
                overlayStopButton.IsEnabled = hasTrack;
            if (overlayVolumeButton != null)
            {
                overlayVolumeButton.Content =
                    PlaybackIcon(musicMuted ? "mute" : "volume");
                overlayVolumeButton.ToolTip =
                    musicMuted ? "取消静音" : "静音（音量跟随系统）";
            }
        }

        private static string ShortMenuText(string text, int maximumLength)
        {
            if (text.Length <= maximumLength)
                return text;
            return text.Substring(0, maximumLength - 1) + "…";
        }

        private void PlayCurrentLyricSong()
        {
            if (string.IsNullOrEmpty(currentLyricSongTitle))
                return;

            string target = NormalizeSongTitle(currentLyricSongTitle);
            AlbumInfo fallbackAlbum = null;
            int fallbackIndex = -1;

            foreach (AlbumInfo album in musicAlbums)
            {
                for (int index = 0; index < album.Tracks.Count; index++)
                {
                    string fileTitle =
                        IOPath.GetFileNameWithoutExtension(album.Tracks[index]);
                    string candidate = NormalizeSongTitle(fileTitle);
                    if (candidate == target)
                    {
                        PlayTrack(album, index);
                        return;
                    }

                    if (fallbackAlbum == null &&
                        target.Length >= 2 &&
                        (candidate.StartsWith(target, StringComparison.OrdinalIgnoreCase) ||
                         candidate.EndsWith(target, StringComparison.OrdinalIgnoreCase)))
                    {
                        fallbackAlbum = album;
                        fallbackIndex = index;
                    }
                }
            }

            if (fallbackAlbum != null)
            {
                PlayTrack(fallbackAlbum, fallbackIndex);
                return;
            }

            sourceText.Text = "—— 未找到《" + currentLyricSongTitle + "》音频";
        }

        private static string NormalizeSongTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
                return string.Empty;

            string value = title
                .Replace("《", string.Empty)
                .Replace("》", string.Empty)
                .Replace("孙燕姿", string.Empty)
                .Trim();

            int position = 0;
            while (position < value.Length && char.IsDigit(value[position]))
                position++;
            while (position < value.Length &&
                   (char.IsWhiteSpace(value[position]) ||
                    value[position] == '.' ||
                    value[position] == '-' ||
                    value[position] == '_' ||
                    value[position] == '．'))
            {
                position++;
            }
            if (position > 0 && position < value.Length)
                value = value.Substring(position);

            System.Text.StringBuilder normalized = new System.Text.StringBuilder();
            foreach (char character in value)
            {
                if (char.IsLetterOrDigit(character))
                    normalized.Append(char.ToLowerInvariant(character));
            }
            return normalized.ToString();
        }

        private bool IsAutoStartEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegistryPath, false))
            {
                return key != null && key.GetValue(AutoStartValueName) != null;
            }
        }

        private void SetAutoStart(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AutoStartRegistryPath))
            {
                if (key == null)
                    return;

                if (enabled)
                {
                    string executablePath = Assembly.GetExecutingAssembly().Location;
                    key.SetValue(
                        AutoStartValueName,
                        "\"" + executablePath + "\"",
                        RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue(AutoStartValueName, false);
                }
            }

            using (RegistryKey settings = Registry.CurrentUser.CreateSubKey(SettingsRegistryPath))
            {
                if (settings != null)
                    settings.SetValue("AutoStart", enabled ? 1 : 0, RegistryValueKind.DWord);
            }
        }

        private void LoadSettings()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsRegistryPath, false))
            {
                if (key == null)
                    return;

                petScale = ReadDouble(key, "Scale", 1.0);
                petScale = Math.Max(0.55, Math.Min(2.0, petScale));
                savedLeft = ReadDouble(key, "Left", double.NaN);
                savedTop = ReadDouble(key, "Top", double.NaN);
                object topmostValue = key.GetValue("Topmost");
                if (topmostValue != null)
                    Topmost = Convert.ToInt32(topmostValue, CultureInfo.InvariantCulture) != 0;

                object autoStartValue = key.GetValue("AutoStart");
                if (autoStartValue != null)
                    SetAutoStart(Convert.ToInt32(autoStartValue, CultureInfo.InvariantCulture) != 0);
            }
        }

        private static double ReadDouble(RegistryKey key, string name, double fallback)
        {
            object value = key.GetValue(name);
            double parsed;
            if (value != null && double.TryParse(
                Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private void SaveSettings()
        {
            if (double.IsNaN(Left) || double.IsNaN(Top))
                return;

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegistryPath))
            {
                if (key == null)
                    return;

                key.SetValue("Left", Left.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
                key.SetValue("Top", Top.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
                key.SetValue("Scale", petScale.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
                key.SetValue("Topmost", Topmost ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("AutoStart", IsAutoStartEnabled() ? 1 : 0, RegistryValueKind.DWord);
            }
        }

        private void ApplySavedPosition()
        {
            if (double.IsNaN(savedLeft) || double.IsNaN(savedTop))
            {
                Left = SystemParameters.WorkArea.Right - Width - 16;
                Top = SystemParameters.WorkArea.Bottom - Height - 16;
                return;
            }

            double minimumVisible = 48;
            double minLeft = SystemParameters.VirtualScreenLeft - Width + minimumVisible;
            double maxLeft = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - minimumVisible;
            double minTop = SystemParameters.VirtualScreenTop - Height + minimumVisible;
            double maxTop = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - minimumVisible;
            Left = Math.Max(minLeft, Math.Min(maxLeft, savedLeft));
            Top = Math.Max(minTop, Math.Min(maxTop, savedTop));
        }

        private MenuItem SizeItem(string title, double scale)
        {
            MenuItem item = new MenuItem();
            item.Header = title;
            item.Click += delegate
            {
                ResizePet(scale);
                SaveSettings();
            };
            return item;
        }

        private void ResizePet(double scale)
        {
            double oldPetCenter = double.NaN;
            double oldPetBottom = double.NaN;
            double oldPetLeft = Canvas.GetLeft(petImage);
            double oldPetTop = Canvas.GetTop(petImage);
            if (!double.IsNaN(oldPetLeft) && !double.IsNaN(oldPetTop) &&
                !double.IsNaN(petImage.Width) && !double.IsNaN(petImage.Height))
            {
                oldPetCenter = Left + oldPetLeft + petImage.Width / 2;
                oldPetBottom = Top + oldPetTop + petImage.Height;
            }

            petScale = Math.Max(0.55, Math.Min(2.0, scale));
            double characterWidth = FrameWidth * petScale;
            double characterHeight = FrameHeight * petScale;
            double sidePadding = Math.Max(24, 34 * petScale);
            double lyricFontSize = Math.Max(11, Math.Min(25, 15 * petScale));
            double sourceFontSize = Math.Max(9, Math.Min(19, 11 * petScale));
            int lyricLength = Math.Max(1, lyricText.Text.Length);
            double targetCharactersPerLine = Math.Max(
                8,
                Math.Min(22, Math.Ceiling(Math.Sqrt(lyricLength * 11.0))));
            double horizontalPadding = 24 * petScale;
            double minimumBubbleWidth = Math.Max(140, 150 * petScale);
            double maximumBubbleWidth = Math.Min(520, SystemParameters.WorkArea.Width * 0.55);
            double desiredBubbleWidth =
                targetCharactersPerLine * lyricFontSize * 1.04 + horizontalPadding;
            double bubbleWidth = Math.Max(
                minimumBubbleWidth,
                Math.Min(maximumBubbleWidth, desiredBubbleWidth));
            double usableTextWidth = Math.Max(80, bubbleWidth - horizontalPadding);
            double pixelsPerDip = 1.0;
            PresentationSource measurementSource = PresentationSource.FromVisual(this);
            if (measurementSource != null && measurementSource.CompositionTarget != null)
                pixelsPerDip = measurementSource.CompositionTarget.TransformToDevice.M11;

            FormattedText measuredLyric = new FormattedText(
                lyricText.Text,
                CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                new Typeface(
                    lyricText.FontFamily,
                    FontStyles.Normal,
                    lyricText.FontWeight,
                    FontStretches.Normal),
                lyricFontSize,
                Brushes.Black,
                pixelsPerDip);
            measuredLyric.MaxTextWidth = usableTextWidth;
            measuredLyric.TextAlignment = TextAlignment.Center;

            double requiredBubbleHeight =
                measuredLyric.Height +
                sourceFontSize * 1.65 +
                18 * petScale;
            double bubbleHeight = Math.Max(58, Math.Max(72 * petScale, requiredBubbleHeight));
            double tailWidth = Math.Max(11, Math.Min(25, 15 * petScale));
            double tailHeight = Math.Max(8, Math.Min(18, 11 * petScale));
            double topPadding = bubbleHeight + Math.Max(14, 18 * petScale);
            double playbackPanelWidth = Math.Max(280, Math.Min(560, 360 * petScale));
            double playbackPanelHeight = Math.Max(112, Math.Min(194, 130 * petScale));
            double playbackPanelGap = Math.Max(5, 7 * petScale);
            double windowWidth = characterWidth + sidePadding * 2;

            if (bubbleWidth + 16 > windowWidth)
                windowWidth = bubbleWidth + 16;
            if (playbackPanelWidth + 16 > windowWidth)
                windowWidth = playbackPanelWidth + 16;

            Width = windowWidth;
            Height =
                characterHeight +
                topPadding +
                playbackPanelGap +
                playbackPanelHeight +
                8;
            root.Width = Width;
            root.Height = Height;

            petImage.Width = characterWidth;
            petImage.Height = characterHeight;
            Canvas.SetLeft(petImage, (windowWidth - characterWidth) / 2);
            Canvas.SetTop(petImage, topPadding);

            bubble.Width = bubbleWidth;
            bubble.Height = bubbleHeight;
            bubble.CornerRadius = new CornerRadius(Math.Max(9, 14 * petScale));
            bubble.BorderThickness = new Thickness(Math.Max(1.25, 2 * petScale));
            bubble.Padding = new Thickness(12 * petScale, 7 * petScale, 12 * petScale, 6 * petScale);
            lyricText.FontSize = lyricFontSize;
            sourceText.FontSize = sourceFontSize;
            Canvas.SetLeft(bubble, (windowWidth - bubbleWidth) / 2);
            Canvas.SetTop(bubble, 0);
            bubbleTail.StrokeThickness = Math.Max(1.25, 2 * petScale);
            bubbleTail.Points = new PointCollection
            {
                new Point(0, 0),
                new Point(tailWidth, 0),
                new Point(tailWidth * 0.53, tailHeight)
            };
            Canvas.SetLeft(bubbleTail, (windowWidth - tailWidth) / 2);
            Canvas.SetTop(bubbleTail, bubbleHeight - 2);

            playbackPanel.Width = playbackPanelWidth;
            playbackPanel.Height = playbackPanelHeight;
            playbackPanel.CornerRadius = new CornerRadius(Math.Max(9, 13 * petScale));
            playbackPanel.BorderThickness = new Thickness(Math.Max(1, 1.5 * petScale));
            playbackPanel.Padding = new Thickness(
                Math.Max(9, 13 * petScale),
                Math.Max(7, 9 * petScale),
                Math.Max(9, 13 * petScale),
                Math.Max(7, 9 * petScale));
            playbackTrackText.FontSize = Math.Max(10, Math.Min(20, 13 * petScale));
            playbackCurrentTimeText.FontSize = Math.Max(9, Math.Min(17, 10 * petScale));
            playbackTotalTimeText.FontSize = playbackCurrentTimeText.FontSize;
            playbackProgressSlider.Height = Math.Max(18, Math.Min(30, 21 * petScale));
            double controlHeight = Math.Max(28, Math.Min(52, 36 * petScale));
            overlayShuffleButton.MinHeight = controlHeight;
            overlayPreviousButton.MinHeight = controlHeight;
            overlayPlayPauseButton.MinHeight = overlayPreviousButton.MinHeight;
            overlayNextButton.MinHeight = overlayPreviousButton.MinHeight;
            overlayStopButton.MinHeight = overlayPreviousButton.MinHeight;
            overlayVolumeButton.MinHeight = overlayPreviousButton.MinHeight;
            double primaryButtonWidth = Math.Max(54, Math.Min(98, 64 * petScale));
            double primaryButtonHeight = Math.Max(40, Math.Min(70, 46 * petScale));
            overlayPlayPauseButton.Width = primaryButtonWidth;
            overlayPlayPauseButton.Height = primaryButtonHeight;
            overlayPlayPauseButton.HorizontalAlignment = HorizontalAlignment.Center;
            overlayPlayPauseButton.VerticalAlignment = VerticalAlignment.Center;
            Border primaryCapsule = overlayPlayPauseButton.Content as Border;
            if (primaryCapsule != null)
            {
                primaryCapsule.Width = primaryButtonWidth;
                primaryCapsule.Height = primaryButtonHeight;
                primaryCapsule.CornerRadius =
                    new CornerRadius(primaryButtonHeight / 2);
                primaryCapsule.Padding = new Thickness(
                    primaryButtonWidth * 0.28,
                    primaryButtonHeight * 0.22,
                    primaryButtonWidth * 0.28,
                    primaryButtonHeight * 0.22);
            }
            Canvas.SetLeft(playbackPanel, (windowWidth - playbackPanelWidth) / 2);
            Canvas.SetTop(
                playbackPanel,
                topPadding + characterHeight + playbackPanelGap);

            if (!double.IsNaN(oldPetCenter) && !double.IsNaN(oldPetBottom))
            {
                Left = oldPetCenter - Canvas.GetLeft(petImage) - petImage.Width / 2;
                Top = oldPetBottom - Canvas.GetTop(petImage) - petImage.Height;
            }
        }

        private void OnLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (playbackPanel.IsMouseOver)
                return;
            dragging = false;
            mouseDownCursor = GetCursorPositionInDips();
            lastDragScreen = mouseDownCursor;
            grabOffset = mouseDownCursor - new Point(Left, Top);
            CaptureMouse();
            e.Handled = true;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || !IsMouseCaptured)
                return;

            Point now = GetCursorPositionInDips();
            Vector delta = now - mouseDownCursor;
            if (!dragging && (Math.Abs(delta.X) > 4 || Math.Abs(delta.Y) > 4))
            {
                dragging = true;
                lastDragScreen = now;
                BeginDragAnimation();
            }

            if (dragging)
            {
                Vector movement = now - lastDragScreen;
                Left = now.X - grabOffset.X;
                Top = now.Y - grabOffset.Y;
                UpdateDragAnimation(movement);
                lastDragScreen = now;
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
                SaveSettings();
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

        private static int[] Sequence(int start, int count)
        {
            int[] result = new int[count];
            for (int i = 0; i < count; i++)
                result[i] = start + i;
            return result;
        }

        private void ScheduleNextIdleAction()
        {
            nextIdleActionAt = DateTime.UtcNow.AddMilliseconds(random.Next(8000, 21001));
        }

        private void ScheduleNextBlink()
        {
            nextBlinkAt = DateTime.UtcNow.AddMilliseconds(random.Next(2800, 3601));
        }

        private Point GetCursorPositionInDips()
        {
            NativePoint native;
            if (!GetCursorPos(out native))
                return mouseDownCursor;

            Point cursor = new Point(native.X, native.Y);
            PresentationSource source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
                cursor = source.CompositionTarget.TransformFromDevice.Transform(cursor);
            return cursor;
        }

        private void BeginDragAnimation()
        {
            singing = false;
            blinkPlaying = false;
            idleActionPlaying = false;
            actionScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            actionScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            actionRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            actionTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            actionTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            dragScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            dragScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            dragRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            dragTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            actionScale.ScaleX = 1;
            actionScale.ScaleY = 1;
            actionRotate.Angle = 0;
            actionTranslate.X = 0;
            actionTranslate.Y = 0;
            dragScale.ScaleX = 1;
            dragScale.ScaleY = 1;
            dragRotate.Angle = 0;
            dragTranslate.Y = 0;
            dragFrame = 0;
            petImage.Source = frames[8];

            DoubleAnimation lift = new DoubleAnimation(0, -8 * petScale, TimeSpan.FromMilliseconds(130));
            lift.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            lift.FillBehavior = FillBehavior.HoldEnd;
            dragTranslate.BeginAnimation(TranslateTransform.YProperty, lift);
        }

        private void UpdateDragAnimation(Vector movement)
        {
            double targetAngle = Math.Max(-15, Math.Min(15, movement.X * 0.85));
            dragRotate.Angle = dragRotate.Angle * 0.62 + targetAngle * 0.38;
            if (movement.X > 0.35)
                facingScale.ScaleX = 1;
            else if (movement.X < -0.35)
                facingScale.ScaleX = -1;

            double stretch = Math.Min(0.10, Math.Abs(movement.X) * 0.004);
            double squeeze = Math.Min(0.07, Math.Abs(movement.Y) * 0.003);
            dragScale.ScaleX = 1 + stretch;
            dragScale.ScaleY = 1 - squeeze;
        }

        private void EndDragAnimation()
        {
            DoubleAnimation settleAngle = new DoubleAnimation(0, TimeSpan.FromMilliseconds(420));
            settleAngle.EasingFunction = new ElasticEase
            {
                EasingMode = EasingMode.EaseOut,
                Oscillations = 2,
                Springiness = 5
            };

            DoubleAnimation settleX = new DoubleAnimation(1, TimeSpan.FromMilliseconds(360));
            DoubleAnimation settleY = new DoubleAnimation(1, TimeSpan.FromMilliseconds(360));
            DoubleAnimation settleLift = new DoubleAnimation(0, TimeSpan.FromMilliseconds(360));
            BackEase settleEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
            settleX.EasingFunction = settleEase;
            settleY.EasingFunction = settleEase;
            settleLift.EasingFunction = settleEase;

            dragRotate.BeginAnimation(RotateTransform.AngleProperty, settleAngle);
            dragScale.BeginAnimation(ScaleTransform.ScaleXProperty, settleX);
            dragScale.BeginAnimation(ScaleTransform.ScaleYProperty, settleY);
            dragTranslate.BeginAnimation(TranslateTransform.YProperty, settleLift);
            facingScale.ScaleX = 1;
            petImage.Source = frames[0];
            ScheduleNextIdleAction();
            ScheduleNextBlink();
        }

        private void StartSingingFeedback()
        {
            singing = true;
            blinkPlaying = false;
            idleActionPlaying = false;
            singingFrame = 0;
            singingUntil = DateTime.UtcNow.AddMilliseconds(3600);

            actionScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            actionScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            actionRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            actionTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            actionTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            actionScale.ScaleX = 1;
            actionScale.ScaleY = 1;
            actionRotate.Angle = 0;
            actionTranslate.X = 0;
            actionTranslate.Y = 0;
            petImage.Source = singingMouthFrames[SingingMouthPattern[0]];
        }

        private void EndSingingFeedback()
        {
            actionScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            actionScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            actionRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            actionTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            actionTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            actionScale.ScaleX = 1;
            actionScale.ScaleY = 1;
            actionRotate.Angle = 0;
            actionTranslate.X = 0;
            actionTranslate.Y = 0;
            ScheduleNextIdleAction();
            ScheduleNextBlink();
        }

        private void ShowLyricBubble()
        {
            int choice;
            do
            {
                choice = random.Next(Lyrics.GetLength(0));
            }
            while (Lyrics.GetLength(0) > 1 && choice == lastLyricIndex);
            lastLyricIndex = choice;
            lyricText.Text = Lyrics[choice, 0];
            currentLyricSongTitle = Lyrics[choice, 1]
                .Replace("《", string.Empty)
                .Replace("》", string.Empty);
            sourceText.Text = "—— 孙燕姿 " + Lyrics[choice, 1];
            bubble.ToolTip = "点击播放《" + currentLyricSongTitle + "》";
            ResizePet(petScale);
            bubble.Visibility = Visibility.Visible;
            bubbleTail.Visibility = Visibility.Visible;
            bubbleTimer.Stop();
            bubbleTimer.Start();
        }

    }

    public static class Program
    {
        private const string SingleInstanceMutexName = @"Local\StefanieDesktopPet.SingleInstance";
        private const string ActivationEventName = @"Local\StefanieDesktopPet.Activate";

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            Mutex instanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            if (!createdNew)
            {
                SignalExistingInstance();
                instanceMutex.Dispose();
                return;
            }

            bool eventCreated;
            EventWaitHandle activationEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                ActivationEventName,
                out eventCreated);
            bool shuttingDown = false;
            Thread activationThread = null;

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                PetWindow window = new PetWindow();

                activationThread = new Thread(delegate()
                {
                    while (true)
                    {
                        activationEvent.WaitOne();
                        if (shuttingDown)
                            return;
                        window.Dispatcher.BeginInvoke(
                            DispatcherPriority.Send,
                            new Action(window.ActivateFromSecondaryInstance));
                    }
                });
                activationThread.IsBackground = true;
                activationThread.Name = "Stefanie activation listener";
                activationThread.Start();

                app.Run(window);
            }
            finally
            {
                shuttingDown = true;
                activationEvent.Set();
                if (activationThread != null)
                    activationThread.Join(500);
                activationEvent.Dispose();
                instanceMutex.ReleaseMutex();
                instanceMutex.Dispose();
            }
        }

        private static void SignalExistingInstance()
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    using (EventWaitHandle activationEvent =
                        EventWaitHandle.OpenExisting(ActivationEventName))
                    {
                        activationEvent.Set();
                        return;
                    }
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    Thread.Sleep(50);
                }
            }
        }
    }
}
