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
}
