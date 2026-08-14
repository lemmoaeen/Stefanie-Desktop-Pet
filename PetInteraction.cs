using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace DesktopPetFriends
{
    public enum PetInteractionKind
    {
        Wave,
        Approach,
        Photo,
        RunTogether
    }

    public enum PetInteractionRequestStatus
    {
        Sent,
        InteractionDisabled,
        DoNotDisturb,
        LocalCooldown,
        NoOnlinePets,
        NoCompatiblePets,
        PartnerUnavailable
    }

    public sealed class PetInteractionRequestResult
    {
        public PetInteractionRequestStatus Status;
        public int RemainingCooldownSeconds;
        public int OnlinePetCount;

        public bool Sent
        {
            get { return Status == PetInteractionRequestStatus.Sent; }
        }

        public string DisplayMessage
        {
            get
            {
                switch (Status)
                {
                    case PetInteractionRequestStatus.InteractionDisabled:
                        return "桌宠互动已关闭，请先在设置中开启。";
                    case PetInteractionRequestStatus.DoNotDisturb:
                        return "勿扰模式已开启，请关闭后再请求互动。";
                    case PetInteractionRequestStatus.LocalCooldown:
                        return "互动正在冷却，还需约 " +
                            Math.Max(1, RemainingCooldownSeconds).ToString() +
                            " 秒。";
                    case PetInteractionRequestStatus.NoOnlinePets:
                        return "当前桌面会话中没有其他在线桌宠。";
                    case PetInteractionRequestStatus.NoCompatiblePets:
                        return "在线桌宠尚未声明支持此互动动作。";
                    case PetInteractionRequestStatus.PartnerUnavailable:
                        if (RemainingCooldownSeconds > 0)
                        {
                            return "在线桌宠正在冷却，还需约 " +
                                RemainingCooldownSeconds.ToString() + " 秒。";
                        }
                        return "在线桌宠当前忙碌或处于勿扰模式，请稍后重试。";
                    default:
                        return string.Empty;
                }
            }
        }
    }

    public sealed class PetPresence
    {
        public int ProtocolVersion;
        public string InstanceId;
        public string ApplicationId;
        public string CharacterName;
        public int ProcessId;
        public double Left;
        public double Top;
        public double Width;
        public double Height;
        public string State;
        public bool InteractionEnabled;
        public bool DoNotDisturb;
        public int CooldownSeconds;
        public long CooldownUntilUtcTicks;
        public long UpdatedUtcTicks;
        public string[] Capabilities;

        public double CenterX { get { return Left + Width / 2.0; } }
        public double CenterY { get { return Top + Height / 2.0; } }
    }

    public sealed class PetInteractionRequest
    {
        public string RequestId;
        public PetInteractionKind Kind;
        public PetPresence Partner;
        public long CreatedUtcTicks;
        public bool UserInitiated;
    }

    public sealed class PetTargetPlacement
    {
        public double Left;
        public double Top;
        public double Gap;
        public bool PlaceLeft;
    }

    public static class PetInteractionLayout
    {
        public static PetTargetPlacement CalculateSideBySide(
            PetPresence own,
            PetPresence partner,
            string ownInstanceId,
            double virtualLeft,
            double virtualTop,
            double virtualWidth,
            double virtualHeight,
            double requestedGap)
        {
            double ownWidth = Math.Max(1.0, own.Width);
            double ownHeight = Math.Max(1.0, own.Height);
            double partnerWidth = Math.Max(1.0, partner.Width);
            double partnerHeight = Math.Max(1.0, partner.Height);
            double gap = Math.Max(12.0, requestedGap);
            bool placeLeft = string.Compare(
                ownInstanceId,
                partner.InstanceId,
                StringComparison.OrdinalIgnoreCase) < 0;

            double groupWidth = ownWidth + gap + partnerWidth;
            double commonCenterX = (own.CenterX + partner.CenterX) / 2.0;
            double groupLeft = commonCenterX - groupWidth / 2.0;
            double virtualRight = virtualLeft + virtualWidth;
            if (groupWidth <= virtualWidth)
            {
                groupLeft = Math.Max(
                    virtualLeft,
                    Math.Min(virtualRight - groupWidth, groupLeft));
            }
            else
            {
                groupLeft = virtualLeft;
            }

            double maximumHeight = Math.Max(ownHeight, partnerHeight);
            double commonBottom =
                (own.Top + ownHeight + partner.Top + partnerHeight) / 2.0;
            double virtualBottom = virtualTop + virtualHeight;
            if (maximumHeight <= virtualHeight)
            {
                commonBottom = Math.Max(
                    virtualTop + maximumHeight,
                    Math.Min(virtualBottom, commonBottom));
            }
            else
            {
                commonBottom = virtualBottom;
            }

            PetTargetPlacement result = new PetTargetPlacement();
            result.PlaceLeft = placeLeft;
            result.Gap = gap;
            result.Left = placeLeft
                ? groupLeft
                : groupLeft + partnerWidth + gap;
            result.Top = commonBottom - ownHeight;
            return result;
        }
    }

    public sealed class PetInteractionBridge : IDisposable
    {
        public const int ProtocolVersion = 1;
        public const string ProtocolRegistryPath =
            @"Software\DesktopPetFriends\Protocol\v1";
        private const string PeersRegistryPath = ProtocolRegistryPath + @"\Peers";
        private const long LiveThresholdTicks = TimeSpan.TicksPerSecond * 5;
        private const long RequestLifetimeTicks = TimeSpan.TicksPerSecond * 15;

        private readonly string applicationId;
        private readonly string instanceId;
        private readonly Random random;
        private DateTime nextAutomaticInteraction;
        private DateTime localCooldownUntil;
        private bool disposed;

        public string CharacterName { get; set; }

        public string InstanceId { get { return instanceId; } }

        public bool AutomaticInteractionsEnabled { get; set; }

        public PetInteractionBridge(string applicationId)
            : this(applicationId, applicationId)
        {
        }

        public PetInteractionBridge(string applicationId, string characterName)
        {
            AutomaticInteractionsEnabled = true;
            this.applicationId = SafeId(applicationId);
            CharacterName = string.IsNullOrWhiteSpace(characterName)
                ? applicationId
                : characterName;
            instanceId = this.applicationId + "." +
                Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
            random = new Random(
                unchecked(Environment.TickCount * 397) ^ instanceId.GetHashCode());
            nextAutomaticInteraction = DateTime.UtcNow.AddSeconds(
                4.0 + random.NextDouble() * 3.0);
        }

        public void Update(
            double left,
            double top,
            double width,
            double height,
            bool enabled,
            bool doNotDisturb,
            string state,
            int cooldownSeconds,
            bool canInteract,
            Action<PetInteractionRequest> interactionCallback)
        {
            if (disposed)
                return;

            cooldownSeconds = Math.Max(3, Math.Min(300, cooldownSeconds));
            long nowTicks = DateTime.UtcNow.Ticks;
            PetPresence current = CreatePresence(
                left, top, width, height, enabled, doNotDisturb,
                state, cooldownSeconds, nowTicks);
            Publish(current);
            ProcessInbox(
                current,
                nowTicks,
                canInteract,
                interactionCallback);

            if (!AutomaticInteractionsEnabled || !enabled || doNotDisturb || !canInteract ||
                DateTime.UtcNow < nextAutomaticInteraction ||
                DateTime.UtcNow < localCooldownUntil)
            {
                return;
            }

            List<PetPresence> nearby = DiscoverNearby(
                left, top, width, height, double.PositiveInfinity, nowTicks);
            foreach (PetPresence partner in nearby)
            {
                if (!CanRequest(partner, nowTicks) ||
                    string.Compare(instanceId, partner.InstanceId,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                PetInteractionRequest localRequest = CreateLocalRequest(
                    PetInteractionKind.Wave,
                    partner,
                    nowTicks,
                    false);
                if (WriteRequest(partner, current, localRequest))
                {
                    BeginCooldown(cooldownSeconds);
                    ScheduleNextAutomaticInteraction();
                    if (interactionCallback != null)
                        interactionCallback(localRequest);
                    break;
                }
            }
        }

        public bool RequestNearest(
            PetInteractionKind kind,
            double left,
            double top,
            double width,
            double height,
            bool enabled,
            bool doNotDisturb,
            string state,
            int cooldownSeconds,
            Action<PetInteractionRequest> localCallback)
        {
            return RequestNearestDetailed(
                kind,
                left,
                top,
                width,
                height,
                enabled,
                doNotDisturb,
                state,
                cooldownSeconds,
                localCallback).Sent;
        }

        public PetInteractionRequestResult RequestNearestDetailed(
            PetInteractionKind kind,
            double left,
            double top,
            double width,
            double height,
            bool enabled,
            bool doNotDisturb,
            string state,
            int cooldownSeconds,
            Action<PetInteractionRequest> localCallback)
        {
            PetInteractionRequestResult result = new PetInteractionRequestResult();
            if (disposed || !enabled)
            {
                result.Status = PetInteractionRequestStatus.InteractionDisabled;
                return result;
            }
            if (doNotDisturb)
            {
                result.Status = PetInteractionRequestStatus.DoNotDisturb;
                return result;
            }
            cooldownSeconds = Math.Max(3, Math.Min(300, cooldownSeconds));
            long nowTicks = DateTime.UtcNow.Ticks;
            PetPresence current = CreatePresence(
                left, top, width, height, enabled, doNotDisturb,
                state, cooldownSeconds, nowTicks);
            Publish(current);
            List<PetPresence> nearby = DiscoverNearby(
                left, top, width, height, double.PositiveInfinity, nowTicks);
            result.OnlinePetCount = nearby.Count;
            if (nearby.Count == 0)
            {
                result.Status = PetInteractionRequestStatus.NoOnlinePets;
                return result;
            }
            bool hasCompatiblePartner = false;
            foreach (PetPresence partner in nearby)
            {
                if (!Supports(partner, kind))
                    continue;
                hasCompatiblePartner = true;
                if (!partner.InteractionEnabled || partner.DoNotDisturb)
                    continue;
                PetInteractionRequest request = CreateLocalRequest(
                    kind,
                    partner,
                    nowTicks,
                    true);
                if (!WriteRequest(partner, current, request))
                    continue;
                BeginCooldown(cooldownSeconds);
                ScheduleNextAutomaticInteraction();
                if (localCallback != null)
                    localCallback(request);
                result.Status = PetInteractionRequestStatus.Sent;
                return result;
            }
            result.Status = hasCompatiblePartner
                ? PetInteractionRequestStatus.PartnerUnavailable
                : PetInteractionRequestStatus.NoCompatiblePets;
            return result;
        }

        public List<PetPresence> DiscoverNearby(
            double left,
            double top,
            double width,
            double height,
            double maximumDistance)
        {
            return DiscoverNearby(
                left, top, width, height, maximumDistance, DateTime.UtcNow.Ticks);
        }

        private List<PetPresence> DiscoverNearby(
            double left,
            double top,
            double width,
            double height,
            double maximumDistance,
            long nowTicks)
        {
            List<PetPresence> records = ReadLivePartners(nowTicks);
            double ownCenterX = left + width / 2.0;
            double ownCenterY = top + height / 2.0;
            records.RemoveAll(delegate(PetPresence partner)
            {
                double deltaX = ownCenterX - partner.CenterX;
                double deltaY = ownCenterY - partner.CenterY;
                return Math.Sqrt(deltaX * deltaX + deltaY * deltaY) > maximumDistance;
            });
            records.Sort(delegate(PetPresence leftPet, PetPresence rightPet)
            {
                double leftDx = ownCenterX - leftPet.CenterX;
                double leftDy = ownCenterY - leftPet.CenterY;
                double rightDx = ownCenterX - rightPet.CenterX;
                double rightDy = ownCenterY - rightPet.CenterY;
                return (leftDx * leftDx + leftDy * leftDy).CompareTo(
                    rightDx * rightDx + rightDy * rightDy);
            });
            return records;
        }

        private void ProcessInbox(
            PetPresence current,
            long nowTicks,
            bool canInteract,
            Action<PetInteractionRequest> interactionCallback)
        {
            string inboxPath = PeerPath(instanceId) + @"\Inbox";
            using (RegistryKey inbox = Registry.CurrentUser.OpenSubKey(inboxPath, false))
            {
                if (inbox == null)
                    return;
                foreach (string requestId in inbox.GetSubKeyNames())
                {
                    PetInteractionRequest request = ReadRequest(inboxPath, requestId, nowTicks);
                    if (request == null)
                    {
                        DeleteRequest(inboxPath, requestId);
                        continue;
                    }
                    if (!current.InteractionEnabled || current.DoNotDisturb)
                    {
                        DeleteRequest(inboxPath, requestId);
                        continue;
                    }
                    if (!canInteract ||
                        (!request.UserInitiated &&
                            DateTime.UtcNow < localCooldownUntil))
                        continue;

                    DeleteRequest(inboxPath, requestId);
                    BeginCooldown(current.CooldownSeconds);
                    ScheduleNextAutomaticInteraction();
                    if (interactionCallback != null)
                        interactionCallback(request);
                    break;
                }
            }
        }

        private static PetInteractionRequest ReadRequest(
            string inboxPath,
            string requestId,
            long nowTicks)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                inboxPath + "\\" + requestId, false))
            {
                if (key == null)
                    return null;
                long created = ReadLong(key, "CreatedUtcTicks");
                if (created <= 0 || nowTicks - created > RequestLifetimeTicks ||
                    created > nowTicks + TimeSpan.TicksPerSecond)
                {
                    return null;
                }
                string sourceId = ReadString(key, "SourceInstanceId");
                PetPresence partner = ReadPet(sourceId);
                if (partner == null)
                {
                    partner = new PetPresence();
                    partner.InstanceId = sourceId;
                    partner.ApplicationId = ReadString(key, "SourceApplicationId");
                    partner.CharacterName = ReadString(key, "SourceCharacterName");
                    partner.Left = ReadDouble(key, "SourceLeft");
                    partner.Top = ReadDouble(key, "SourceTop");
                    partner.Width = ReadDouble(key, "SourceWidth");
                    partner.Height = ReadDouble(key, "SourceHeight");
                    partner.State = ReadString(key, "SourceState");
                }
                PetInteractionKind kind;
                if (!Enum.TryParse(ReadString(key, "Kind"), true, out kind))
                    kind = PetInteractionKind.Wave;
                PetInteractionRequest request = new PetInteractionRequest();
                request.RequestId = requestId;
                request.Kind = kind;
                request.Partner = partner;
                request.CreatedUtcTicks = created;
                request.UserInitiated = ReadInt(
                    key,
                    "UserInitiated",
                    0) != 0;
                return request;
            }
        }

        private static void DeleteRequest(string inboxPath, string requestId)
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(
                    inboxPath + "\\" + requestId, false);
            }
            catch
            {
            }
        }

        private PetPresence CreatePresence(
            double left,
            double top,
            double width,
            double height,
            bool enabled,
            bool doNotDisturb,
            string state,
            int cooldownSeconds,
            long nowTicks)
        {
            PetPresence record = new PetPresence();
            record.ProtocolVersion = ProtocolVersion;
            record.InstanceId = instanceId;
            record.ApplicationId = applicationId;
            record.CharacterName = CharacterName;
            record.ProcessId = Process.GetCurrentProcess().Id;
            record.Left = left;
            record.Top = top;
            record.Width = width;
            record.Height = height;
            record.State = string.IsNullOrWhiteSpace(state) ? "neutral" : state;
            record.InteractionEnabled = enabled;
            record.DoNotDisturb = doNotDisturb;
            record.CooldownSeconds = cooldownSeconds;
            record.CooldownUntilUtcTicks = Math.Max(
                localCooldownUntil.Ticks,
                nowTicks);
            record.UpdatedUtcTicks = nowTicks;
            record.Capabilities = new string[]
            {
                "wave", "approach", "photo", "run-together"
            };
            return record;
        }

        private void Publish(PetPresence record)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(
                PeerPath(instanceId)))
            {
                if (key == null)
                    return;
                key.SetValue("ProtocolVersion", ProtocolVersion, RegistryValueKind.DWord);
                key.SetValue("InstanceId", record.InstanceId, RegistryValueKind.String);
                key.SetValue("ApplicationId", record.ApplicationId, RegistryValueKind.String);
                key.SetValue("CharacterName", record.CharacterName, RegistryValueKind.String);
                key.SetValue("ProcessId", record.ProcessId, RegistryValueKind.DWord);
                key.SetValue("Left", ToText(record.Left), RegistryValueKind.String);
                key.SetValue("Top", ToText(record.Top), RegistryValueKind.String);
                key.SetValue("Width", ToText(record.Width), RegistryValueKind.String);
                key.SetValue("Height", ToText(record.Height), RegistryValueKind.String);
                key.SetValue("State", record.State, RegistryValueKind.String);
                key.SetValue("UpdatedUtcTicks", record.UpdatedUtcTicks, RegistryValueKind.QWord);
                key.SetValue("InteractionEnabled", record.InteractionEnabled ? 1 : 0,
                    RegistryValueKind.DWord);
                key.SetValue("DoNotDisturb", record.DoNotDisturb ? 1 : 0,
                    RegistryValueKind.DWord);
                key.SetValue("CooldownSeconds", record.CooldownSeconds,
                    RegistryValueKind.DWord);
                key.SetValue("CooldownUntilUtcTicks", record.CooldownUntilUtcTicks,
                    RegistryValueKind.QWord);
                key.SetValue("Capabilities", record.Capabilities,
                    RegistryValueKind.MultiString);
            }
        }

        private static bool WriteRequest(
            PetPresence target,
            PetPresence source,
            PetInteractionRequest request)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(
                    PeerPath(target.InstanceId) + @"\Inbox\" + request.RequestId))
                {
                    if (key == null)
                        return false;
                    key.SetValue("ProtocolVersion", ProtocolVersion,
                        RegistryValueKind.DWord);
                    key.SetValue("Kind", request.Kind.ToString(),
                        RegistryValueKind.String);
                    key.SetValue("CreatedUtcTicks", request.CreatedUtcTicks,
                        RegistryValueKind.QWord);
                    key.SetValue(
                        "UserInitiated",
                        request.UserInitiated ? 1 : 0,
                        RegistryValueKind.DWord);
                    key.SetValue("SourceInstanceId", source.InstanceId,
                        RegistryValueKind.String);
                    key.SetValue("SourceApplicationId", source.ApplicationId,
                        RegistryValueKind.String);
                    key.SetValue("SourceCharacterName", source.CharacterName,
                        RegistryValueKind.String);
                    key.SetValue("SourceLeft", ToText(source.Left), RegistryValueKind.String);
                    key.SetValue("SourceTop", ToText(source.Top), RegistryValueKind.String);
                    key.SetValue("SourceWidth", ToText(source.Width), RegistryValueKind.String);
                    key.SetValue("SourceHeight", ToText(source.Height), RegistryValueKind.String);
                    key.SetValue("SourceState", source.State, RegistryValueKind.String);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static PetInteractionRequest CreateLocalRequest(
            PetInteractionKind kind,
            PetPresence partner,
            long nowTicks,
            bool userInitiated)
        {
            PetInteractionRequest request = new PetInteractionRequest();
            request.RequestId = nowTicks.ToString("X16", CultureInfo.InvariantCulture) + "-" +
                Guid.NewGuid().ToString("N");
            request.Kind = kind;
            request.Partner = partner;
            request.CreatedUtcTicks = nowTicks;
            request.UserInitiated = userInitiated;
            return request;
        }

        private static bool CanRequest(PetPresence partner, long nowTicks)
        {
            return partner != null &&
                partner.InteractionEnabled &&
                !partner.DoNotDisturb &&
                partner.CooldownUntilUtcTicks <= nowTicks;
        }

        private static bool Supports(PetPresence partner, PetInteractionKind kind)
        {
            string expected = kind == PetInteractionKind.RunTogether
                ? "run-together"
                : kind.ToString().ToLowerInvariant();
            if (partner.Capabilities == null || partner.Capabilities.Length == 0)
                return kind == PetInteractionKind.Wave;
            foreach (string capability in partner.Capabilities)
            {
                if (string.Equals(capability, expected, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private List<PetPresence> ReadLivePartners(long nowTicks)
        {
            List<PetPresence> records = new List<PetPresence>();
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(
                PeersRegistryPath, false))
            {
                if (root == null)
                    return records;
                foreach (string peerId in root.GetSubKeyNames())
                {
                    if (string.Equals(peerId, instanceId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    PetPresence record = ReadPet(peerId);
                    if (record == null ||
                        nowTicks - record.UpdatedUtcTicks > LiveThresholdTicks ||
                        record.UpdatedUtcTicks > nowTicks + TimeSpan.TicksPerSecond)
                    {
                        continue;
                    }
                    records.Add(record);
                }
            }
            return records;
        }

        private static PetPresence ReadPet(string peerId)
        {
            if (string.IsNullOrWhiteSpace(peerId))
                return null;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                PeerPath(peerId), false))
            {
                if (key == null)
                    return null;
                PetPresence record = new PetPresence();
                record.ProtocolVersion = ReadInt(key, "ProtocolVersion", 1);
                record.InstanceId = ReadString(key, "InstanceId");
                if (string.IsNullOrWhiteSpace(record.InstanceId))
                    record.InstanceId = peerId;
                record.ApplicationId = ReadString(key, "ApplicationId");
                record.CharacterName = ReadString(key, "CharacterName");
                record.ProcessId = ReadInt(key, "ProcessId", 0);
                record.Left = ReadDouble(key, "Left");
                record.Top = ReadDouble(key, "Top");
                record.Width = ReadDouble(key, "Width");
                record.Height = ReadDouble(key, "Height");
                record.State = ReadString(key, "State");
                record.UpdatedUtcTicks = ReadLong(key, "UpdatedUtcTicks");
                record.InteractionEnabled = ReadBool(key, "InteractionEnabled", true);
                record.DoNotDisturb = ReadBool(key, "DoNotDisturb", false);
                record.CooldownSeconds = ReadInt(key, "CooldownSeconds", 20);
                record.CooldownUntilUtcTicks = ReadLong(key, "CooldownUntilUtcTicks");
                record.Capabilities = key.GetValue("Capabilities") as string[];
                return record;
            }
        }

        private void BeginCooldown(int seconds)
        {
            localCooldownUntil = DateTime.UtcNow.AddSeconds(seconds);
        }

        private void ScheduleNextAutomaticInteraction()
        {
            nextAutomaticInteraction = DateTime.UtcNow.AddSeconds(
                18.0 + random.NextDouble() * 15.0);
        }

        private static string PeerPath(string peerId)
        {
            return PeersRegistryPath + "\\" + SafeId(peerId);
        }

        private static string SafeId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "pet";
            char[] characters = value.ToCharArray();
            for (int index = 0; index < characters.Length; index++)
            {
                char character = characters[index];
                if (!char.IsLetterOrDigit(character) &&
                    character != '-' && character != '_' && character != '.')
                {
                    characters[index] = '_';
                }
            }
            return new string(characters);
        }

        private static string ToText(double value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string ReadString(RegistryKey key, string name)
        {
            object value = key.GetValue(name);
            return value == null
                ? string.Empty
                : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static double ReadDouble(RegistryKey key, string name)
        {
            double parsed;
            if (!double.TryParse(
                ReadString(key, name),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out parsed))
            {
                return 0.0;
            }
            return parsed;
        }

        private static int ReadInt(RegistryKey key, string name, int fallback)
        {
            object value = key.GetValue(name);
            if (value == null)
                return fallback;
            try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static long ReadLong(RegistryKey key, string name)
        {
            object value = key.GetValue(name);
            if (value == null)
                return 0L;
            try { return Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch { return 0L; }
        }

        private static bool ReadBool(
            RegistryKey key,
            string name,
            bool fallback)
        {
            return ReadInt(key, name, fallback ? 1 : 0) != 0;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(PeerPath(instanceId), false);
            }
            catch
            {
            }
        }
    }
}
