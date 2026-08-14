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
        private void LoadMusicLibrary()
        {
            musicAlbums.Clear();
            invalidMusicLibraryPaths.Clear();

            Dictionary<string, AlbumInfo> albums =
                new Dictionary<string, AlbumInfo>(StringComparer.CurrentCultureIgnoreCase);
            HashSet<string> knownTracks =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string libraryPath in musicLibraryPaths.ToArray())
            {
                if (!Directory.Exists(libraryPath))
                {
                    invalidMusicLibraryPaths.Add(libraryPath);
                    continue;
                }
                AddAudioFiles(albums, knownTracks, libraryPath);
            }

            foreach (AlbumInfo album in albums.Values)
            {
                album.Tracks.Sort(delegate(TrackInfo left, TrackInfo right)
                {
                    int byTitle = StringComparer.CurrentCultureIgnoreCase.Compare(
                        left.Title,
                        right.Title);
                    if (byTitle != 0)
                        return byTitle;
                    return StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path);
                });
                musicAlbums.Add(album);
            }
            musicAlbums.Sort(delegate(AlbumInfo left, AlbumInfo right)
            {
                return StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name);
            });
            int trackCount = 0;
            foreach (AlbumInfo album in musicAlbums)
                trackCount += album.Tracks.Count;
            DesktopPetFriends.PetLog.Write(
                "音乐库刷新：" + musicAlbums.Count.ToString(
                    CultureInfo.InvariantCulture) + " 张专辑，" +
                trackCount.ToString(CultureInfo.InvariantCulture) + " 首歌曲，" +
                invalidMusicLibraryPaths.Count.ToString(
                    CultureInfo.InvariantCulture) + " 个失效目录");
        }

        private static void AddAudioFiles(
            Dictionary<string, AlbumInfo> albums,
            HashSet<string> knownTracks,
            string libraryRoot)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(libraryRoot, "*", SearchOption.AllDirectories);
            }
            catch
            {
                return;
            }

            Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
            foreach (string file in files)
            {
                if (!IsSupportedAudioFile(file) || !knownTracks.Add(file))
                    continue;

                TrackInfo track = ReadTrackInfo(file, libraryRoot);
                AlbumInfo album;
                if (!albums.TryGetValue(track.Album, out album))
                {
                    album = new AlbumInfo();
                    album.Name = track.Album;
                    albums.Add(track.Album, album);
                }
                album.Tracks.Add(track);
            }
        }

        private static bool IsSupportedAudioFile(string path)
        {
            string extension = IOPath.GetExtension(path).ToLowerInvariant();
            return extension == ".mp3" ||
                extension == ".flac" ||
                extension == ".wav" ||
                extension == ".wma" ||
                extension == ".m4a" ||
                extension == ".aac" ||
                extension == ".ogg";
        }

        private static TrackInfo ReadTrackInfo(string path, string libraryRoot)
        {
            TrackInfo track = new TrackInfo();
            track.Path = path;
            track.Title = IOPath.GetFileNameWithoutExtension(path);
            track.Album = FallbackAlbumName(path, libraryRoot);
            track.Artist = string.Empty;

            try
            {
                ReadEmbeddedAudioTags(track);
            }
            catch
            {
            }

            IPropertyStore store = null;
            try
            {
                Guid interfaceId = typeof(IPropertyStore).GUID;
                SHGetPropertyStoreFromParsingName(
                    path,
                    IntPtr.Zero,
                    0,
                    ref interfaceId,
                    out store);
                string taggedTitle = ReadPropertyString(store, TitlePropertyKey);
                string taggedAlbum = ReadPropertyString(store, AlbumPropertyKey);
                string taggedArtist = ReadPropertyString(store, ArtistPropertyKey);
                if (!string.IsNullOrWhiteSpace(taggedTitle))
                    track.Title = taggedTitle.Trim();
                if (!string.IsNullOrWhiteSpace(taggedAlbum))
                    track.Album = taggedAlbum.Trim();
                if (!string.IsNullOrWhiteSpace(taggedArtist))
                    track.Artist = taggedArtist.Trim();
            }
            catch
            {
            }
            finally
            {
                if (store != null && Marshal.IsComObject(store))
                    Marshal.FinalReleaseComObject(store);
            }

            return track;
        }

        private static void ReadEmbeddedAudioTags(TrackInfo track)
        {
            string extension = IOPath.GetExtension(track.Path).ToLowerInvariant();
            if (extension == ".flac")
                ReadFlacTags(track);
            else if (extension == ".mp3")
                ReadId3Tags(track);
        }

        private static void ReadFlacTags(TrackInfo track)
        {
            using (FileStream stream = File.Open(
                track.Path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8))
            {
                byte[] signature = reader.ReadBytes(4);
                if (signature.Length != 4 ||
                    signature[0] != (byte)'f' ||
                    signature[1] != (byte)'L' ||
                    signature[2] != (byte)'a' ||
                    signature[3] != (byte)'C')
                {
                    return;
                }

                bool lastBlock = false;
                while (!lastBlock && stream.Position + 4 <= stream.Length)
                {
                    byte header = reader.ReadByte();
                    lastBlock = (header & 0x80) != 0;
                    int blockType = header & 0x7F;
                    int blockLength =
                        (reader.ReadByte() << 16) |
                        (reader.ReadByte() << 8) |
                        reader.ReadByte();
                    if (blockLength < 0 || stream.Position + blockLength > stream.Length)
                        return;
                    if (blockType != 4)
                    {
                        stream.Seek(blockLength, SeekOrigin.Current);
                        continue;
                    }

                    long blockEnd = stream.Position + blockLength;
                    uint vendorLength = reader.ReadUInt32();
                    if (vendorLength > blockLength || stream.Position + vendorLength > blockEnd)
                        return;
                    stream.Seek(vendorLength, SeekOrigin.Current);
                    if (stream.Position + 4 > blockEnd)
                        return;
                    uint commentCount = reader.ReadUInt32();
                    for (uint index = 0; index < commentCount && stream.Position + 4 <= blockEnd; index++)
                    {
                        uint commentLength = reader.ReadUInt32();
                        if (commentLength > 1024 * 1024 ||
                            stream.Position + commentLength > blockEnd)
                        {
                            return;
                        }
                        string comment = Encoding.UTF8.GetString(
                            reader.ReadBytes((int)commentLength));
                        ApplyTagComment(track, comment);
                    }
                    return;
                }
            }
        }

        private static void ApplyTagComment(TrackInfo track, string comment)
        {
            int separator = comment.IndexOf('=');
            if (separator <= 0)
                return;
            string name = comment.Substring(0, separator).Trim();
            string value = comment.Substring(separator + 1).Trim().TrimEnd('\0');
            if (value.Length == 0)
                return;
            if (name.Equals("TITLE", StringComparison.OrdinalIgnoreCase))
                track.Title = value;
            else if (name.Equals("ALBUM", StringComparison.OrdinalIgnoreCase))
                track.Album = value;
            else if (name.Equals("ARTIST", StringComparison.OrdinalIgnoreCase) ||
                     (string.IsNullOrWhiteSpace(track.Artist) &&
                      name.Equals("ALBUMARTIST", StringComparison.OrdinalIgnoreCase)))
                track.Artist = value;
        }

        private static void ReadId3Tags(TrackInfo track)
        {
            using (FileStream stream = File.Open(
                track.Path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                byte[] header = reader.ReadBytes(10);
                if (header.Length != 10 ||
                    header[0] != (byte)'I' ||
                    header[1] != (byte)'D' ||
                    header[2] != (byte)'3')
                {
                    return;
                }

                int version = header[3];
                if (version < 2 || version > 4)
                    return;
                int tagSize = SynchSafeInt(header, 6);
                if (tagSize <= 0 || tagSize > 32 * 1024 * 1024)
                    return;
                byte[] tag = reader.ReadBytes(tagSize);
                int position = 0;
                while (position < tag.Length)
                {
                    string frameId;
                    int frameSize;
                    int headerSize;
                    if (version == 2)
                    {
                        if (position + 6 > tag.Length)
                            break;
                        frameId = Encoding.ASCII.GetString(tag, position, 3);
                        frameSize =
                            (tag[position + 3] << 16) |
                            (tag[position + 4] << 8) |
                            tag[position + 5];
                        headerSize = 6;
                    }
                    else
                    {
                        if (position + 10 > tag.Length)
                            break;
                        frameId = Encoding.ASCII.GetString(tag, position, 4);
                        frameSize = version == 4
                            ? SynchSafeInt(tag, position + 4)
                            : BigEndianInt(tag, position + 4);
                        headerSize = 10;
                    }

                    if (string.IsNullOrWhiteSpace(frameId) || frameId[0] == '\0' || frameSize <= 0)
                        break;
                    int valueOffset = position + headerSize;
                    if (valueOffset + frameSize > tag.Length)
                        break;

                    bool titleFrame = frameId == "TIT2" || frameId == "TT2";
                    bool albumFrame = frameId == "TALB" || frameId == "TAL";
                    bool artistFrame = frameId == "TPE1" || frameId == "TP1";
                    if ((titleFrame || albumFrame || artistFrame) && frameSize > 1)
                    {
                        string value = DecodeId3Text(tag, valueOffset, frameSize).Trim().TrimEnd('\0');
                        if (value.Length > 0)
                        {
                            if (titleFrame)
                                track.Title = value;
                            else if (albumFrame)
                                track.Album = value;
                            else
                                track.Artist = value;
                        }
                    }
                    position = valueOffset + frameSize;
                }
            }
        }

        private static int SynchSafeInt(byte[] bytes, int offset)
        {
            return ((bytes[offset] & 0x7F) << 21) |
                ((bytes[offset + 1] & 0x7F) << 14) |
                ((bytes[offset + 2] & 0x7F) << 7) |
                (bytes[offset + 3] & 0x7F);
        }

        private static int BigEndianInt(byte[] bytes, int offset)
        {
            return (bytes[offset] << 24) |
                (bytes[offset + 1] << 16) |
                (bytes[offset + 2] << 8) |
                bytes[offset + 3];
        }

        private static string DecodeId3Text(byte[] bytes, int offset, int length)
        {
            byte encoding = bytes[offset];
            int textOffset = offset + 1;
            int textLength = length - 1;
            if (textLength <= 0)
                return string.Empty;
            if (encoding == 1)
                return Encoding.Unicode.GetString(bytes, textOffset, textLength);
            if (encoding == 2)
                return Encoding.BigEndianUnicode.GetString(bytes, textOffset, textLength);
            if (encoding == 3)
                return Encoding.UTF8.GetString(bytes, textOffset, textLength);
            return Encoding.GetEncoding(28591).GetString(bytes, textOffset, textLength);
        }

        private static string ReadPropertyString(
            IPropertyStore store,
            PropertyKey propertyKey)
        {
            if (store == null)
                return string.Empty;

            PropVariant value;
            int result = store.GetValue(ref propertyKey, out value);
            if (result < 0)
                return string.Empty;

            IntPtr text = IntPtr.Zero;
            try
            {
                if (PropVariantToStringAlloc(ref value, out text) < 0 || text == IntPtr.Zero)
                    return string.Empty;
                return Marshal.PtrToStringUni(text) ?? string.Empty;
            }
            finally
            {
                if (text != IntPtr.Zero)
                    Marshal.FreeCoTaskMem(text);
                PropVariantClear(ref value);
            }
        }

        private static string FallbackAlbumName(string path, string libraryRoot)
        {
            string root = libraryRoot.TrimEnd(
                IOPath.DirectorySeparatorChar,
                IOPath.AltDirectorySeparatorChar);
            string relative = path.Length > root.Length
                ? path.Substring(root.Length).TrimStart(
                    IOPath.DirectorySeparatorChar,
                    IOPath.AltDirectorySeparatorChar)
                : IOPath.GetFileName(path);
            string[] parts = relative.Split(
                new char[] { IOPath.DirectorySeparatorChar, IOPath.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 1)
                return "单曲";
            return CleanAlbumName(parts[0]);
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

        private void ShowMusicSetupIfNeeded()
        {
            if (!musicSetupCompleted)
            {
                ShowMusicSetupGuide();
                return;
            }
            ShowMissingMusicFolderPrompt();
        }

        private void ShowMusicSetupGuide()
        {
            Window guide = new Window();
            guide.Title = "Stefanie 音乐设置";
            guide.Width = 460;
            guide.Height = 285;
            guide.ResizeMode = ResizeMode.NoResize;
            guide.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            guide.ShowInTaskbar = false;
            guide.Owner = this;
            guide.Topmost = Topmost;
            guide.Background = new SolidColorBrush(Color.FromRgb(255, 249, 252));

            StackPanel content = new StackPanel();
            content.Margin = new Thickness(26, 22, 26, 20);

            TextBlock title = new TextBlock();
            title.Text = invalidMusicLibraryPaths.Count > 0
                ? "原音乐目录已失效"
                : "为 Stefanie 添加音乐";
            title.FontFamily = new FontFamily("Microsoft YaHei UI");
            title.FontSize = 21;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = new SolidColorBrush(Color.FromRgb(45, 36, 42));
            content.Children.Add(title);

            TextBlock description = new TextBlock();
            description.Margin = new Thickness(0, 9, 0, 20);
            description.TextWrapping = TextWrapping.Wrap;
            description.FontFamily = new FontFamily("Microsoft YaHei UI");
            description.FontSize = 13.5;
            description.Foreground = new SolidColorBrush(Color.FromRgb(92, 76, 84));
            description.Text =
                "你可以添加若干音乐文件，或选择一个已有音乐文件夹。" +
                "Stefanie 会读取歌曲标签中的歌手、专辑和曲名，并在文件变化后自动刷新。";
            content.Children.Add(description);

            Button addFiles = MusicSetupButton("添加音乐文件");
            addFiles.Click += delegate
            {
                if (AddMusicFiles(guide))
                {
                    musicSetupCompleted = true;
                    SaveMusicPreferences();
                    guide.DialogResult = true;
                }
            };
            content.Children.Add(addFiles);

            Button chooseFolder = MusicSetupButton("选择音乐文件夹");
            chooseFolder.Margin = new Thickness(0, 8, 0, 0);
            chooseFolder.Click += delegate
            {
                if (ChooseMusicFolder(null, guide))
                {
                    musicSetupCompleted = true;
                    SaveMusicPreferences();
                    guide.DialogResult = true;
                }
            };
            content.Children.Add(chooseFolder);

            Button later = new Button();
            later.Content = "稍后再说";
            later.HorizontalAlignment = HorizontalAlignment.Right;
            later.Margin = new Thickness(0, 11, 0, 0);
            later.Padding = new Thickness(14, 4, 14, 4);
            later.FontFamily = new FontFamily("Microsoft YaHei UI");
            later.Click += delegate
            {
                musicSetupCompleted = true;
                SaveMusicPreferences();
                guide.DialogResult = false;
            };
            content.Children.Add(later);

            guide.Content = content;
            guide.ShowDialog();
        }

        private static Button MusicSetupButton(string text)
        {
            Button button = new Button();
            button.Content = text;
            button.Height = 38;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.FontFamily = new FontFamily("Microsoft YaHei UI");
            button.FontSize = 14;
            button.FontWeight = FontWeights.SemiBold;
            button.Foreground = Brushes.White;
            button.Background = new SolidColorBrush(Color.FromRgb(196, 73, 106));
            button.BorderThickness = new Thickness(0);
            return button;
        }

        private bool AddMusicFiles()
        {
            return AddMusicFiles(this);
        }

        private bool AddMusicFiles(Window dialogOwner)
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Title = "添加音乐文件";
            dialog.Multiselect = true;
            dialog.Filter =
                "音乐文件|*.mp3;*.flac;*.wav;*.wma;*.m4a;*.aac;*.ogg|所有文件|*.*";
            if (dialog.ShowDialog(dialogOwner) != true)
                return false;

            Directory.CreateDirectory(ImportedMusicDirectory);
            int importedCount = 0;
            int failedCount = 0;
            foreach (string source in dialog.FileNames)
            {
                if (!IsSupportedAudioFile(source))
                {
                    failedCount++;
                    continue;
                }
                try
                {
                    string destination = UniqueImportPath(
                        ImportedMusicDirectory,
                        IOPath.GetFileName(source));
                    File.Copy(source, destination, false);
                    importedCount++;
                }
                catch
                {
                    failedCount++;
                }
            }

            AddMusicLibraryPath(ImportedMusicDirectory);
            SaveMusicPreferences();
            RefreshMusicLibrary(false);
            MessageBox.Show(
                dialogOwner,
                "已添加 " + importedCount.ToString(CultureInfo.InvariantCulture) +
                " 首歌曲。" +
                (failedCount > 0
                    ? "\n另有 " + failedCount.ToString(CultureInfo.InvariantCulture) + " 个文件未能添加。"
                    : string.Empty),
                "Stefanie",
                MessageBoxButton.OK,
                failedCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            return importedCount > 0;
        }

        private static string UniqueImportPath(string directory, string fileName)
        {
            string candidate = IOPath.Combine(directory, fileName);
            if (!File.Exists(candidate))
                return candidate;

            string name = IOPath.GetFileNameWithoutExtension(fileName);
            string extension = IOPath.GetExtension(fileName);
            for (int number = 2; number < 10000; number++)
            {
                candidate = IOPath.Combine(
                    directory,
                    name + " (" + number.ToString(CultureInfo.InvariantCulture) + ")" + extension);
                if (!File.Exists(candidate))
                    return candidate;
            }
            return IOPath.Combine(directory, Guid.NewGuid().ToString("N") + extension);
        }

        private bool ChooseMusicFolder(string pathToReplace)
        {
            return ChooseMusicFolder(pathToReplace, this);
        }

        private bool ChooseMusicFolder(string pathToReplace, Window dialogOwner)
        {
            using (System.Windows.Forms.FolderBrowserDialog dialog =
                new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = pathToReplace == null
                    ? "选择包含音乐的文件夹"
                    : "原目录已失效，请选择替代文件夹：\n" + pathToReplace;
                dialog.ShowNewFolderButton = false;
                if (dialog.ShowDialog(new Win32DialogOwner(dialogOwner)) !=
                        System.Windows.Forms.DialogResult.OK ||
                    string.IsNullOrWhiteSpace(dialog.SelectedPath))
                {
                    return false;
                }

                string selectedPath = IOPath.GetFullPath(dialog.SelectedPath);
                if (pathToReplace != null)
                    RemoveMusicLibraryPath(pathToReplace);
                AddMusicLibraryPath(selectedPath);
                musicSetupCompleted = true;
                repairPromptShown = false;
                SaveMusicPreferences();
                RefreshMusicLibrary(false);
                return true;
            }
        }

        private void AddMusicLibraryPath(string path)
        {
            string fullPath;
            try { fullPath = IOPath.GetFullPath(path); }
            catch { return; }

            foreach (string existing in musicLibraryPaths)
            {
                if (string.Equals(existing, fullPath, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            musicLibraryPaths.Add(fullPath);
        }

        private void RemoveMusicLibraryPath(string path)
        {
            for (int index = musicLibraryPaths.Count - 1; index >= 0; index--)
            {
                if (string.Equals(
                    musicLibraryPaths[index],
                    path,
                    StringComparison.OrdinalIgnoreCase))
                {
                    musicLibraryPaths.RemoveAt(index);
                }
            }
        }

        private void RefreshMusicLibrary(bool showRepairPrompt)
        {
            string playingPath = currentTrackPath;
            LoadMusicLibrary();

            if (!string.IsNullOrWhiteSpace(playingPath))
            {
                bool found = false;
                foreach (AlbumInfo album in musicAlbums)
                {
                    for (int index = 0; index < album.Tracks.Count; index++)
                    {
                        if (string.Equals(
                            album.Tracks[index].Path,
                            playingPath,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            currentAlbum = album;
                            currentTrackIndex = index;
                            found = true;
                            break;
                        }
                    }
                    if (found)
                        break;
                }
            }

            ConfigureMusicLibraryWatchers();
            BuildContextMenu();
            if (showRepairPrompt)
                ShowMissingMusicFolderPrompt();
        }

        private void ConfigureMusicLibraryWatchers()
        {
            DisposeMusicLibraryWatchers();
            foreach (string path in musicLibraryPaths)
            {
                if (!Directory.Exists(path))
                    continue;
                try
                {
                    FileSystemWatcher watcher = new FileSystemWatcher(path);
                    watcher.IncludeSubdirectories = true;
                    watcher.NotifyFilter =
                        NotifyFilters.FileName |
                        NotifyFilters.DirectoryName |
                        NotifyFilters.LastWrite |
                        NotifyFilters.Size;
                    watcher.Created += OnMusicLibraryChanged;
                    watcher.Deleted += OnMusicLibraryChanged;
                    watcher.Changed += OnMusicLibraryChanged;
                    watcher.Renamed += OnMusicLibraryRenamed;
                    watcher.Error += OnMusicLibraryWatcherError;
                    watcher.EnableRaisingEvents = true;
                    musicLibraryWatchers.Add(watcher);
                }
                catch
                {
                }
            }
        }

        private void DisposeMusicLibraryWatchers()
        {
            foreach (FileSystemWatcher watcher in musicLibraryWatchers)
            {
                try
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Dispose();
                }
                catch
                {
                }
            }
            musicLibraryWatchers.Clear();
        }

        private void OnMusicLibraryChanged(object sender, FileSystemEventArgs e)
        {
            ScheduleMusicLibraryRefresh();
        }

        private void OnMusicLibraryRenamed(object sender, RenamedEventArgs e)
        {
            ScheduleMusicLibraryRefresh();
        }

        private void OnMusicLibraryWatcherError(object sender, ErrorEventArgs e)
        {
            ScheduleMusicLibraryRefresh();
        }

        private void ScheduleMusicLibraryRefresh()
        {
            Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(delegate
                {
                    musicRefreshTimer.Stop();
                    musicRefreshTimer.Start();
                }));
        }

        private void ShowMissingMusicFolderPrompt()
        {
            if (invalidMusicLibraryPaths.Count == 0 || repairPromptShown || !IsLoaded)
                return;

            repairPromptShown = true;
            string missingPath = null;
            foreach (string path in invalidMusicLibraryPaths)
            {
                missingPath = path;
                break;
            }
            if (missingPath == null)
                return;

            MessageBoxResult result = MessageBox.Show(
                this,
                "音乐目录已失效：\n" + missingPath +
                "\n\n是否现在选择一个替代文件夹？",
                "Stefanie 音乐目录需要修复",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
                ChooseMusicFolder(missingPath);
        }

        private void BuildMusicMenu(ContextMenu contextMenu)
        {
            MenuItem musicMenu = new MenuItem();
            musicMenu.Header = "歌曲 · 孙燕姿";

            MenuItem addFilesItem = new MenuItem();
            addFilesItem.Header = "添加音乐文件…";
            addFilesItem.Click += delegate { AddMusicFiles(); };
            musicMenu.Items.Add(addFilesItem);

            MenuItem chooseFolderItem = new MenuItem();
            chooseFolderItem.Header = "选择音乐文件夹…";
            chooseFolderItem.Click += delegate { ChooseMusicFolder(null); };
            musicMenu.Items.Add(chooseFolderItem);

            if (invalidMusicLibraryPaths.Count > 0)
            {
                MenuItem repairItem = new MenuItem();
                repairItem.Header = "修复失效的音乐目录…";
                repairItem.Foreground = new SolidColorBrush(Color.FromRgb(183, 60, 68));
                repairItem.Click += delegate
                {
                    repairPromptShown = false;
                    ShowMissingMusicFolderPrompt();
                };
                musicMenu.Items.Add(repairItem);
            }

            if (musicLibraryPaths.Count > 0)
            {
                MenuItem foldersItem = new MenuItem();
                foldersItem.Header = "已选择的音乐目录";
                foreach (string path in musicLibraryPaths)
                {
                    MenuItem pathItem = new MenuItem();
                    pathItem.Header = invalidMusicLibraryPaths.Contains(path)
                        ? "⚠ " + path
                        : path;
                    pathItem.IsEnabled = false;
                    foldersItem.Items.Add(pathItem);
                }
                musicMenu.Items.Add(foldersItem);
            }

            musicMenu.Items.Add(new Separator());

            if (musicAlbums.Count == 0)
            {
                MenuItem unavailable = new MenuItem();
                unavailable.Header = musicLibraryPaths.Count == 0
                    ? "尚未设置音乐目录"
                    : "目录中尚未找到可播放歌曲";
                unavailable.IsEnabled = false;
                musicMenu.Items.Add(unavailable);
            }
            else
            {
                currentTrackMenuItem = null;
                foreach (AlbumInfo album in musicAlbums)
                {
                    MenuItem albumMenu = new MenuItem();
                    albumMenu.Header = album.Name;
                    album.TrackMenuItems.Clear();

                    for (int index = 0; index < album.Tracks.Count; index++)
                    {
                        int selectedIndex = index;
                        AlbumInfo selectedAlbum = album;
                        MenuItem trackMenu = new MenuItem();
                        trackMenu.Header = album.Tracks[index].DisplayTitle;
                        trackMenu.IsCheckable = true;
                        trackMenu.IsChecked = !string.IsNullOrWhiteSpace(currentTrackPath) &&
                            string.Equals(
                                currentTrackPath,
                                album.Tracks[index].Path,
                                StringComparison.OrdinalIgnoreCase);
                        if (trackMenu.IsChecked)
                            currentTrackMenuItem = trackMenu;
                        trackMenu.Click += delegate
                        {
                            PlayTrack(selectedAlbum, selectedIndex);
                        };
                        album.TrackMenuItems.Add(trackMenu);
                        albumMenu.Items.Add(trackMenu);
                    }

                    musicMenu.Items.Add(albumMenu);
                }
            }

            MenuItem playbackMenu = new MenuItem();
            playbackMenu.Header = "播放控制";

            nowPlayingMenuItem = new MenuItem();
            nowPlayingMenuItem.Header =
                musicActive && currentAlbum != null && currentTrackIndex >= 0
                    ? "正在播放：" + ShortMenuText(
                        currentAlbum.Tracks[currentTrackIndex].Title,
                        34)
                    : "尚未播放";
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

            TrackInfo track = album.Tracks[trackIndex];
            string trackPath = track.Path;
            currentTrackPath = trackPath;
            musicPlayer.Stop();
            musicPlayer.Close();
            musicPlayer.Open(new Uri(trackPath, UriKind.Absolute));
            musicPlayer.Play();

            nowPlayingMenuItem.Header =
                "正在播放：" + ShortMenuText(track.Title, 34);
            playbackTrackText.Text =
                album.Name + " · " + track.DisplayTitle;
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
                        currentAlbum.Tracks[currentTrackIndex].Title,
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
                currentTrackPath = null;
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
            currentTrackPath = null;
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
            int fallbackCount = 0;

            foreach (AlbumInfo album in musicAlbums)
            {
                for (int index = 0; index < album.Tracks.Count; index++)
                {
                    string fileTitle = album.Tracks[index].Title;
                    string candidate = NormalizeSongTitle(fileTitle);
                    if (candidate == target)
                    {
                        PlayTrack(album, index);
                        return;
                    }

                    if (target.Length >= 2 &&
                        (candidate.StartsWith(target, StringComparison.OrdinalIgnoreCase) ||
                         candidate.EndsWith(target, StringComparison.OrdinalIgnoreCase)))
                    {
                        fallbackAlbum = album;
                        fallbackIndex = index;
                        fallbackCount++;
                    }
                }
            }

            if (fallbackAlbum != null && fallbackCount == 1)
            {
                PlayTrack(fallbackAlbum, fallbackIndex);
                return;
            }

            sourceText.Text = "—— 未找到《" + currentLyricSongTitle + "》音频";
        }

        private static string NormalizeSongTitle(string title)
        {
            return DesktopPetFriends.PetSongMatcher.Normalize(title, "孙燕姿");
        }
    }
}
