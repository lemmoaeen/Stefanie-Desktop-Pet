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
        private void ShowSettingsWindow()
        {
            Rect bounds = GetVisiblePetBounds();
            List<DesktopPetFriends.PetPresence> nearby = interactionBridge.DiscoverNearby(
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                double.PositiveInfinity);
            DesktopPetFriends.PetUserSettings settings =
                new DesktopPetFriends.PetUserSettings();
            settings.Topmost = Topmost;
            settings.AutoStart = IsAutoStartEnabled();
            settings.InteractionEnabled = petInteractionEnabled;
            settings.DoNotDisturb = doNotDisturb;
            settings.InteractionCooldownSeconds = interactionCooldownSeconds;
            settings.Scale = petScale;
            settings.MinimumScale = 0.55;
            settings.MaximumScale = 2.0;
            settings.AnimationFrequencyPercent = animationFrequencyPercent;
            settings.ReduceMotion = reduceMotion;
            settings.ReadMusicDirectories = delegate
            {
                return musicLibraryPaths.ToArray();
            };
            settings.AddMusicFiles = delegate(Window owner)
            {
                return AddMusicFiles(owner);
            };
            settings.ChooseMusicFolder = delegate(Window owner)
            {
                return ChooseMusicFolder(null, owner);
            };
            settings.CheckUpdates = delegate(Window owner)
            {
                DesktopPetFriends.PetUpdateChecker.OpenLatestRelease(
                    owner,
                    "https://github.com/lemmoaeen/Stefanie-Desktop-Pet");
            };
            settings.ViewLog = DesktopPetFriends.PetLog.Open;
            if (!DesktopPetFriends.PetSettingsDialog.Show(
                this,
                "Stefanie",
                settings,
                nearby))
            {
                return;
            }

            Topmost = settings.Topmost;
            SetAutoStart(settings.AutoStart);
            petInteractionEnabled = settings.InteractionEnabled;
            doNotDisturb = settings.DoNotDisturb;
            interactionCooldownSeconds = settings.InteractionCooldownSeconds;
            animationFrequencyPercent = settings.AnimationFrequencyPercent;
            reduceMotion = settings.ReduceMotion;
            ResizePet(settings.Scale);
            if (settings.ResetRequested)
            {
                savedLeft = double.NaN;
                savedTop = double.NaN;
                ApplySavedPosition();
            }
            ScheduleNextIdleAction();
            ScheduleNextBlink();
            SaveSettings();
            BuildContextMenu();
            DesktopPetFriends.PetLog.Write(
                settings.ResetRequested ? "恢复默认设置" : "保存设置");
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
                if (key != null)
                {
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

                    object interactionValue = key.GetValue("PetInteractionEnabled");
                    if (interactionValue != null)
                        petInteractionEnabled = Convert.ToInt32(
                            interactionValue,
                            CultureInfo.InvariantCulture) != 0;

                    object doNotDisturbValue = key.GetValue("DoNotDisturb");
                    if (doNotDisturbValue != null)
                        doNotDisturb = Convert.ToInt32(
                            doNotDisturbValue,
                            CultureInfo.InvariantCulture) != 0;
                    object cooldownValue = key.GetValue("InteractionCooldownSeconds");
                    if (cooldownValue != null)
                    {
                        interactionCooldownSeconds = Math.Max(
                            5,
                            Math.Min(
                                120,
                                Convert.ToInt32(
                                    cooldownValue,
                                    CultureInfo.InvariantCulture)));
                    }

                    object animationFrequencyValue = key.GetValue(
                        "AnimationFrequencyPercent");
                    if (animationFrequencyValue != null)
                    {
                        animationFrequencyPercent = Math.Max(
                            50,
                            Math.Min(
                                180,
                                Convert.ToInt32(
                                    animationFrequencyValue,
                                    CultureInfo.InvariantCulture)));
                    }

                    object reduceMotionValue = key.GetValue("ReduceMotion");
                    if (reduceMotionValue != null)
                        reduceMotion = Convert.ToInt32(
                            reduceMotionValue,
                            CultureInfo.InvariantCulture) != 0;

                    object setupValue = key.GetValue("MusicSetupCompleted");
                    if (setupValue != null)
                    {
                        musicSetupCompleted = Convert.ToInt32(
                            setupValue,
                            CultureInfo.InvariantCulture) != 0;
                    }

                    string[] savedMusicFolders = key.GetValue("MusicFolders") as string[];
                    if (savedMusicFolders != null)
                    {
                        foreach (string path in savedMusicFolders)
                        {
                            if (!string.IsNullOrWhiteSpace(path))
                                AddMusicLibraryPath(path);
                        }
                    }
                }
            }

            if (musicLibraryPaths.Count == 0 && Directory.Exists(LegacyMusicLibraryPath))
                AddMusicLibraryPath(LegacyMusicLibraryPath);
            if (Directory.Exists(ImportedMusicDirectory))
                AddMusicLibraryPath(ImportedMusicDirectory);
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
            SaveMusicPreferences();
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
                key.SetValue(
                    "PetInteractionEnabled",
                    petInteractionEnabled ? 1 : 0,
                    RegistryValueKind.DWord);
                key.SetValue(
                    "DoNotDisturb",
                    doNotDisturb ? 1 : 0,
                    RegistryValueKind.DWord);
                key.SetValue(
                    "InteractionCooldownSeconds",
                    interactionCooldownSeconds,
                    RegistryValueKind.DWord);
                key.SetValue(
                    "AnimationFrequencyPercent",
                    animationFrequencyPercent,
                    RegistryValueKind.DWord);
                key.SetValue("ReduceMotion", reduceMotion ? 1 : 0,
                    RegistryValueKind.DWord);
            }
        }

        private void SaveMusicPreferences()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegistryPath))
            {
                if (key == null)
                    return;
                key.SetValue(
                    "MusicFolders",
                    musicLibraryPaths.ToArray(),
                    RegistryValueKind.MultiString);
                key.SetValue(
                    "MusicSetupCompleted",
                    musicSetupCompleted ? 1 : 0,
                    RegistryValueKind.DWord);
            }
        }

        private void ApplySavedPosition()
        {
            if (double.IsNaN(savedLeft) || double.IsNaN(savedTop))
            {
                ResetPosition();
                return;
            }
            Left = savedLeft;
            Top = savedTop;
            EnsureVisibleOnCurrentDisplays(true);
        }

        private void ResetPosition()
        {
            BeginAnimation(Window.LeftProperty, null);
            BeginAnimation(Window.TopProperty, null);
            Left = SystemParameters.WorkArea.Right - Width - 24;
            Top = SystemParameters.WorkArea.Bottom - Height - 24;
            EnsureVisibleOnCurrentDisplays(false);
            savedLeft = Left;
            savedTop = Top;
            DesktopPetFriends.PetLog.Write("桌宠位置已重置");
        }

        private void EnsureVisibleOnCurrentDisplays(bool logCorrection)
        {
            double characterLeft = Canvas.GetLeft(petImage);
            double characterTop = Canvas.GetTop(petImage);
            if (double.IsNaN(characterLeft))
                characterLeft = 0.0;
            if (double.IsNaN(characterTop))
                characterTop = 0.0;
            double characterWidth = petImage.Width > 0.0
                ? petImage.Width
                : FrameWidth * petScale;
            double characterHeight = petImage.Height > 0.0
                ? petImage.Height
                : FrameHeight * petScale;
            DesktopPetFriends.PetScreenPosition position =
                DesktopPetFriends.PetDisplayGuard.ClampContent(
                    Left, Top, Width, Height,
                    characterLeft, characterTop,
                    characterWidth, characterHeight,
                    SystemParameters.VirtualScreenLeft,
                    SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth,
                    SystemParameters.VirtualScreenHeight,
                    Math.Min(64 * petScale, Width * 0.45));
            bool changed = Math.Abs(Left - position.Left) > 0.5 ||
                Math.Abs(Top - position.Top) > 0.5;
            Left = position.Left;
            Top = position.Top;
            if (changed && logCorrection)
                DesktopPetFriends.PetLog.Write(
                    "显示器布局变化，桌宠已自动移回可见区域");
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
    }
}
