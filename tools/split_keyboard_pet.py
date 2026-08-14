from __future__ import annotations

import re
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "KeyboardPet.cs"

MODULES = {
    "KeyboardPet.Animation.cs": [
        "LoadFrames", "AnalyzeCharacterPalette", "ScaleColor", "BlendColor",
        "LoadSingingMouthFrames", "HandlePetInteraction", "StartWaveInteraction",
        "StartRunTogether", "StartInteractionRun", "MoveForInteraction",
        "AnimateWindowTo", "Sequence", "ScheduleNextIdleAction",
        "ScheduleNextBlink", "BeginDragAnimation", "UpdateDragAnimation",
        "EndDragAnimation", "StartSingingFeedback", "EndSingingFeedback",
    ],
    "KeyboardPet.Music.cs": [
        "LoadMusicLibrary", "AddAudioFiles", "IsSupportedAudioFile",
        "ReadTrackInfo", "ReadEmbeddedAudioTags", "ReadFlacTags",
        "ApplyTagComment", "ReadId3Tags", "SynchSafeInt", "BigEndianInt",
        "DecodeId3Text", "ReadPropertyString", "FallbackAlbumName",
        "CleanAlbumName", "ShowMusicSetupIfNeeded", "ShowMusicSetupGuide",
        "MusicSetupButton", "AddMusicFiles", "UniqueImportPath",
        "ChooseMusicFolder", "AddMusicLibraryPath", "RemoveMusicLibraryPath",
        "RefreshMusicLibrary", "ConfigureMusicLibraryWatchers",
        "DisposeMusicLibraryWatchers", "OnMusicLibraryChanged",
        "OnMusicLibraryRenamed", "OnMusicLibraryWatcherError",
        "ScheduleMusicLibraryRefresh", "ShowMissingMusicFolderPrompt",
        "BuildMusicMenu", "PlaybackButton", "SetPrimaryButtonIcon",
        "FlatIconButtonTemplate", "PlaybackSliderTemplate", "PlaybackIcon",
        "ShowPlaybackPanel", "HidePlaybackPanel", "HidePlaybackPanelImmediately",
        "SchedulePlaybackPanelHide", "OnMusicOpened", "UpdatePlaybackProgress",
        "UpdatePlaybackTimeText", "FormatPlaybackTime", "PlayTrack",
        "OnMusicEnded", "OnMusicFailed", "PlayNextTrack", "PlayPreviousTrack",
        "TogglePlayPause", "StopMusic", "UpdatePlaybackControls",
        "ShortMenuText", "PlayCurrentLyricSong", "NormalizeSongTitle",
    ],
    "KeyboardPet.Bubble.cs": ["ResizePet", "ShowLyricBubble"],
    "KeyboardPet.Settings.cs": [
        "ShowSettingsWindow", "IsAutoStartEnabled", "SetAutoStart",
        "LoadSettings", "ReadDouble", "SaveSettings", "SaveMusicPreferences",
        "ApplySavedPosition", "SizeItem",
    ],
    "KeyboardPet.Window.cs": [
        "PetWindow", "UpdatePetInteraction", "GetVisiblePetBounds",
        "CurrentInteractionState", "RequestPetInteraction", "BuildContextMenu",
        "AddInteractionRequestItem", "OnLeftButtonDown", "OnMouseMove",
        "OnLeftButtonUp", "OnMouseWheel", "ActivateFromSecondaryInstance",
        "GetCursorPositionInDips",
    ],
}


def matching_brace(text: str, opening: int) -> int:
    depth = 0
    state = "code"
    i = opening
    while i < len(text):
        c = text[i]
        n = text[i + 1] if i + 1 < len(text) else ""
        if state == "code":
            if c == '"':
                state = "string"
            elif c == "'":
                state = "char"
            elif c == "/" and n == "/":
                state = "line_comment"
                i += 1
            elif c == "/" and n == "*":
                state = "block_comment"
                i += 1
            elif c == "{":
                depth += 1
            elif c == "}":
                depth -= 1
                if depth == 0:
                    return i
        elif state == "string":
            if c == "\\":
                i += 1
            elif c == '"':
                state = "code"
        elif state == "char":
            if c == "\\":
                i += 1
            elif c == "'":
                state = "code"
        elif state == "line_comment":
            if c in "\r\n":
                state = "code"
        elif state == "block_comment" and c == "*" and n == "/":
            state = "code"
            i += 1
        i += 1
    raise ValueError("Unmatched brace")


def method_span(text: str, name: str) -> tuple[int, int]:
    if name == "PetWindow":
        pattern = r"^        public PetWindow\s*\("
    else:
        pattern = rf"^        (?:public|private|protected|internal)\b[^\r\n]*\b{re.escape(name)}\s*\("
    matches = list(re.finditer(pattern, text, re.MULTILINE))
    if not matches:
        raise ValueError(f"Method not found: {name}")
    # Overloads are intentionally moved together.
    spans = []
    for match in matches:
        opening = text.find("{", match.end())
        semicolon = text.find(";", match.end(), opening if opening >= 0 else len(text))
        if opening < 0 or semicolon >= 0:
            continue
        closing = matching_brace(text, opening)
        end = closing + 1
        while end < len(text) and text[end] in "\r\n":
            end += 1
        spans.append((match.start(), end))
    if not spans:
        raise ValueError(f"Method body not found: {name}")
    return spans[0] if len(spans) == 1 else (spans[0][0], spans[-1][1])


def main() -> None:
    text = SOURCE.read_text(encoding="utf-8")
    if "public sealed partial class PetWindow" in text:
        raise SystemExit("KeyboardPet.cs is already split")

    prefix = text[: text.index("namespace KeyboardPet")]
    removals: list[tuple[int, int]] = []
    extracted_names: set[str] = set()

    for filename, names in MODULES.items():
        bodies = []
        for name in names:
            if name in extracted_names:
                raise ValueError(f"Duplicate method assignment: {name}")
            start, end = method_span(text, name)
            bodies.append(text[start:end].rstrip())
            removals.append((start, end))
            extracted_names.add(name)
        module = (
            prefix
            + "namespace KeyboardPet\n{\n"
            + "    public sealed partial class PetWindow\n    {\n"
            + "\n\n".join(bodies)
            + "\n    }\n}\n"
        )
        (ROOT / filename).write_text(module, encoding="utf-8", newline="")

    program_start = text.index("    public static class Program")
    program_open = text.index("{", program_start)
    program_end = matching_brace(text, program_open) + 1
    program_body = text[program_start:program_end]
    single_instance = prefix + "namespace KeyboardPet\n{\n" + program_body + "\n}\n"
    (ROOT / "KeyboardPet.SingleInstance.cs").write_text(
        single_instance, encoding="utf-8", newline=""
    )
    removals.append((program_start, program_end))

    for start, end in sorted(removals, reverse=True):
        text = text[:start] + text[end:]
    text = text.replace(
        "public sealed class PetWindow : Window",
        "public sealed partial class PetWindow : Window",
        1,
    )
    text = re.sub(r"\n{3,}", "\n\n", text)
    SOURCE.write_text(text, encoding="utf-8", newline="")

    if len(SOURCE.read_text(encoding="utf-8").splitlines()) >= 2000:
        raise ValueError("Core file is still 2000 lines or longer")


if __name__ == "__main__":
    main()
