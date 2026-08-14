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

        private void HandlePetInteraction(
            DesktopPetFriends.PetInteractionRequest request)
        {
            if (request == null || dragging || singing || doNotDisturb)
                return;
            DesktopPetFriends.PetLog.Write(
                "收到桌宠互动：" + request.Kind.ToString());
            if (request.Kind == DesktopPetFriends.PetInteractionKind.Approach)
            {
                MoveForInteraction(request.Partner, false, StartWaveInteraction);
            }
            else if (request.Kind == DesktopPetFriends.PetInteractionKind.Photo)
            {
                MoveForInteraction(request.Partner, true, StartWaveInteraction);
            }
            else if (request.Kind == DesktopPetFriends.PetInteractionKind.RunTogether)
            {
                StartRunTogether(request.Partner);
            }
            else
            {
                StartWaveInteraction();
            }
        }

        private void StartWaveInteraction()
        {
            if (dragging || singing)
                return;
            coordinatedRunning = false;
            coordinatedApproaching = false;
            blinkPlaying = false;
            idleActionPlaying = true;
            autoActionIndex = 3;
            actionFrame = 0;
            petImage.Source = frames[24];
            ScheduleNextIdleAction();
            ScheduleNextBlink();
        }

        private void StartRunTogether(DesktopPetFriends.PetPresence partner)
        {
            if (dragging || singing)
                return;
            Rect ownBounds = GetVisiblePetBounds();
            StartInteractionRun(
                partner == null ||
                    partner.CenterX >= ownBounds.Left + ownBounds.Width / 2.0,
                3200,
                false);
        }

        private void StartInteractionRun(
            bool faceRight,
            int durationMilliseconds,
            bool approaching)
        {
            coordinatedRunning = true;
            coordinatedApproaching = approaching;
            idleActionPlaying = false;
            blinkPlaying = false;
            actionFrame = 0;
            coordinatedRunSequenceIndex = faceRight ? 1 : 2;
            coordinatedRunUntil = DateTime.UtcNow.AddMilliseconds(
                durationMilliseconds);
        }

        private void MoveForInteraction(
            DesktopPetFriends.PetPresence partner,
            bool photoPosition,
            Action completed)
        {
            if (partner == null)
            {
                if (completed != null)
                    completed();
                return;
            }

            Rect own = GetVisiblePetBounds();
            DesktopPetFriends.PetPresence ownPresence =
                new DesktopPetFriends.PetPresence();
            ownPresence.Left = own.Left;
            ownPresence.Top = own.Top;
            ownPresence.Width = own.Width;
            ownPresence.Height = own.Height;
            DesktopPetFriends.PetTargetPlacement placement =
                DesktopPetFriends.PetInteractionLayout.CalculateSideBySide(
                    ownPresence,
                    partner,
                    interactionBridge.InstanceId,
                    SystemParameters.VirtualScreenLeft,
                    SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth,
                    SystemParameters.VirtualScreenHeight,
                    photoPosition ? 20.0 : 14.0);
            double targetLeft = Left + placement.Left - own.Left;
            double targetTop = Top + placement.Top - own.Top;
            if (!photoPosition)
            {
                if (!reduceMotion)
                    StartInteractionRun(targetLeft >= Left, 1020, true);
            }
            AnimateWindowTo(
                targetLeft,
                targetTop,
                reduceMotion ? 1 : (photoPosition ? 520 : 900),
                delegate
                {
                    coordinatedRunning = false;
                    coordinatedApproaching = false;
                    if (completed != null)
                        completed();
                });
        }

        private void AnimateWindowTo(
            double targetLeft,
            double targetTop,
            int durationMilliseconds,
            Action completed)
        {
            DoubleAnimation leftAnimation = new DoubleAnimation(
                Left,
                targetLeft,
                TimeSpan.FromMilliseconds(durationMilliseconds));
            DoubleAnimation topAnimation = new DoubleAnimation(
                Top,
                targetTop,
                TimeSpan.FromMilliseconds(durationMilliseconds));
            leftAnimation.EasingFunction = new QuadraticEase
            {
                EasingMode = EasingMode.EaseInOut
            };
            topAnimation.EasingFunction = leftAnimation.EasingFunction;
            leftAnimation.FillBehavior = FillBehavior.Stop;
            topAnimation.FillBehavior = FillBehavior.Stop;
            topAnimation.Completed += delegate
            {
                BeginAnimation(Window.LeftProperty, null);
                BeginAnimation(Window.TopProperty, null);
                Left = targetLeft;
                Top = targetTop;
                SaveSettings();
                if (completed != null)
                    completed();
            };
            BeginAnimation(Window.LeftProperty, leftAnimation);
            BeginAnimation(Window.TopProperty, topAnimation);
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
            double delay = random.Next(8000, 21001) *
                100.0 / animationFrequencyPercent;
            nextIdleActionAt = DateTime.UtcNow.AddMilliseconds(delay);
        }

        private void ScheduleNextBlink()
        {
            double delay = random.Next(2800, 3601) *
                100.0 / animationFrequencyPercent;
            nextBlinkAt = DateTime.UtcNow.AddMilliseconds(delay);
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
    }
}
