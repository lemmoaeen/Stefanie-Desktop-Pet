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
    public sealed partial class PetWindow : Window
    {
        private const int FrameWidth = 192;
        private const int FrameHeight = 208;
        private const int SheetColumns = 8;
        private const int SheetRows = 11;
        private const string AutoStartValueName = "StefanieDesktopPet";
        private const string AutoStartRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegistryPath = @"Software\StefanieDesktopPet";
        private const string LegacyMusicLibraryPath = @"D:\BaiduNetdiskDownload\总";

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
        private readonly DispatcherTimer interactionTimer;
        private readonly DispatcherTimer musicRefreshTimer;
        private readonly DesktopPetFriends.PetInteractionBridge interactionBridge;
        private DesktopPetFriends.PetTrayController trayController;
        private readonly MediaPlayer musicPlayer = new MediaPlayer();
        private readonly List<ImageSource> frames = new List<ImageSource>();
        private readonly List<ImageSource> singingMouthFrames = new List<ImageSource>();
        private readonly List<AlbumInfo> musicAlbums = new List<AlbumInfo>();
        private readonly List<string> musicLibraryPaths = new List<string>();
        private readonly List<FileSystemWatcher> musicLibraryWatchers =
            new List<FileSystemWatcher>();
        private readonly HashSet<string> invalidMusicLibraryPaths =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
        private string currentTrackPath;
        private bool musicPaused;
        private bool musicActive;
        private bool shuffleEnabled;
        private bool musicMuted;
        private bool seekingPlayback;
        private bool pointerOverPet;
        private bool pointerOverPlaybackPanel;
        private bool petInteractionEnabled = true;
        private bool doNotDisturb;
        private int interactionCooldownSeconds = 24;
        private int animationFrequencyPercent = 100;
        private bool coordinatedRunning;
        private bool coordinatedApproaching;
        private DateTime coordinatedRunUntil;
        private int coordinatedRunSequenceIndex = 1;
        private bool musicSetupCompleted;
        private bool repairPromptShown;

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
        private NativePoint mouseDownCursorPixels;
        private NativePoint lastDragPixels;
        private int grabOffsetPixelsX;
        private int grabOffsetPixelsY;
        private IntPtr dragWindowHandle;
        private bool reduceMotion;
        private readonly DesktopPetFriends.PetRuntimePausePolicy runtimePausePolicy =
            new DesktopPetFriends.PetRuntimePausePolicy();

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
            public readonly List<TrackInfo> Tracks = new List<TrackInfo>();
            public readonly List<MenuItem> TrackMenuItems = new List<MenuItem>();
        }

        private sealed class TrackInfo
        {
            public string Path;
            public string Title;
            public string Album;
            public string Artist;

            public string DisplayTitle
            {
                get
                {
                    if (string.IsNullOrWhiteSpace(Artist))
                        return Title;
                    return Artist + " — " + Title;
                }
            }
        }

        private sealed class Win32DialogOwner : System.Windows.Forms.IWin32Window
        {
            private readonly IntPtr handle;

            public Win32DialogOwner(Window window)
            {
                handle = window == null
                    ? IntPtr.Zero
                    : new WindowInteropHelper(window).Handle;
            }

            public IntPtr Handle
            {
                get { return handle; }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid FormatId;
            public uint PropertyId;

            public PropertyKey(string formatId, uint propertyId)
            {
                FormatId = new Guid(formatId);
                PropertyId = propertyId;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropVariant
        {
            public ushort ValueType;
            public ushort Reserved1;
            public ushort Reserved2;
            public ushort Reserved3;
            public IntPtr PointerValue;
            public int IntegerValue;
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig]
            int GetCount(out uint propertyCount);

            [PreserveSig]
            int GetAt(uint propertyIndex, out PropertyKey key);

            [PreserveSig]
            int GetValue(ref PropertyKey key, out PropVariant value);

            [PreserveSig]
            int SetValue(ref PropertyKey key, ref PropVariant value);

            [PreserveSig]
            int Commit();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(
            IntPtr windowHandle,
            out NativeRect rectangle);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr windowHandle,
            IntPtr insertAfter,
            int left,
            int top,
            int width,
            int height,
            uint flags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr windowHandle);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr windowHandle, int command);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHGetPropertyStoreFromParsingName(
            string path,
            IntPtr bindContext,
            uint flags,
            ref Guid interfaceId,
            [MarshalAs(UnmanagedType.Interface)] out IPropertyStore propertyStore);

        [DllImport("propsys.dll", CharSet = CharSet.Unicode)]
        private static extern int PropVariantToStringAlloc(
            ref PropVariant value,
            out IntPtr text);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        private static readonly PropertyKey TitlePropertyKey =
            new PropertyKey("F29F85E0-4FF9-1068-AB91-08002B27B3D9", 2);
        private static readonly PropertyKey AlbumPropertyKey =
            new PropertyKey("56A3372E-CE9C-11D2-9F0E-006097C686F6", 4);
        private static readonly PropertyKey ArtistPropertyKey =
            new PropertyKey("A0C69A99-21C8-4671-8703-7934162FCF1D", 2);

        private static string ImportedMusicDirectory
        {
            get
            {
                string music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                if (string.IsNullOrWhiteSpace(music))
                {
                    music = IOPath.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Stefanie");
                }
                return IOPath.Combine(music, "Stefanie", "我的音乐");
            }
        }

    }

}
