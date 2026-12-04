# Third-party software in Candy

Candy.Desktop uses osu!framework and its native libraries. Candy.Web uses the Microsoft Edge WebView2 SDK. The redistributable runtime files and third-party code keep their respective licenses. Upstream notices are included in the licenses directory.

- osu!framework is MIT licensed. Its BASS audio engine has separate Un4seen terms. BASS is free for noncommercial use by a noncommercial entity without monetisation. Other uses require the applicable platform license. The BASS add-ons also carry their own terms. [Un4seen licensing](https://www.un4seen.com/bass.html#license)
- The Windows native libraries include FFmpeg 4.3.3 as separate, replaceable DLLs. Their embedded license string specifies LGPL 2.1 or later. [FFmpeg 4.3.3 source](https://ffmpeg.org/releases/ffmpeg-4.3.3.tar.xz)
- OpenTabletDriver is linked as separate assemblies and licensed under LGPL 3.0 or later. [Source for release v0.6.8.1](https://github.com/OpenTabletDriver/OpenTabletDriver/tree/v0.6.8.1)
- osu!framework's transitive dependency SixLabors.ImageSharp is used under Apache License 2.0 under section 2 of the upstream split license. Candy pins the framework's 3.x dependency to 3.2.1. [ImageSharp license](https://github.com/SixLabors/ImageSharp/blob/v3.2.1/LICENSE)
- The packaged .NET runtime and Windows Desktop runtime carry their own licenses. The app requires the separately distributed Microsoft Edge WebView2 Evergreen Runtime to play YouTube Music. [Microsoft runtime downloads](https://developer.microsoft.com/microsoft-edge/webview2/#download-section)
- Barlow Condensed, Inter and Noto fonts retain their accompanying font notices. CandyPlayerSans in the companion is a renamed Noto Sans KR subset distributed under the SIL Open Font License. The notice files for osu!framework's own fonts are included as well.

- Font Awesome Free icon artwork and fonts used by the renderer retain their respective CC BY 4.0 and SIL OFL 1.1 terms. The upstream package notice is in `licenses/FontAwesome-Free-5.15.4.txt`. [Font Awesome Free](https://github.com/FortAwesome/Font-Awesome/blob/5.15.4/LICENSE.txt)

## Bitmap fonts from osu!resources

Candy.Desktop contains the original Inter Regular, SemiBold and Bold bitmap fonts and the Noto Hangul bitmap font from osu!resources release 2026.1203.0 at commit `2eb0624c0d07b3a218a1ba87e0f1dde1bb60f902`. The binary font descriptors and corresponding PNG pages retain their upstream contents. Inter is © 2016–2019 The Inter Project Authors, licensed under SIL Open Font License 1.1. The upstream Noto font directory supplies the Apache License 2.0. The original notices accompany these assets in `licenses/osu-resources-Inter-OFL.txt` and `licenses/osu-resources-Noto-Apache-2.0.txt`. [Inter source and notice](https://github.com/ppy/osu-resources/tree/2eb0624c0d07b3a218a1ba87e0f1dde1bb60f902/osu.Game.Resources/Fonts/Inter) · [Noto source and notice](https://github.com/ppy/osu-resources/tree/2eb0624c0d07b3a218a1ba87e0f1dde1bb60f902/osu.Game.Resources/Fonts/Noto)

## osu!lazer UI source

Candy includes source from osu!lazer commit `78282ec7ff692bc06498313a341cb7b300f349b6`, © 2025 ppy Pty Ltd. See `licenses/osu-lazer-MIT.txt` for its MIT license. The local paths below are relative to `Candy.Desktop/ThirdParty/osu`. The skyline artwork, four bundled tracks, triangle-border fragment shader and short UI feedback sounds were created for Candy. [Upstream source tree](https://github.com/ppy/osu/tree/78282ec7ff692bc06498313a341cb7b300f349b6)

| Local file | Source form | Pinned upstream file |
| --- | --- | --- |
| `Buttons/HoverClickSounds.cs` | Unmodified | [Graphics/UserInterface/HoverClickSounds.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/HoverClickSounds.cs) |
| `Buttons/HoverSampleDebounceComponent.cs` | Adapted | [Graphics/UserInterface/HoverSampleDebounceComponent.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/HoverSampleDebounceComponent.cs) |
| `Buttons/HoverSampleSet.cs` | Unmodified | [Graphics/UserInterface/HoverSampleSet.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/HoverSampleSet.cs) |
| `Buttons/HoverSounds.cs` | Unmodified | [Graphics/UserInterface/HoverSounds.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/HoverSounds.cs) |
| `Buttons/IScreenFooterButton.cs` | Unmodified | [Screens/Footer/IScreenFooterButton.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Footer/IScreenFooterButton.cs) |
| `Buttons/OsuAnimatedButton.cs` | Unmodified | [Graphics/UserInterface/OsuAnimatedButton.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuAnimatedButton.cs) |
| `Buttons/OsuClickableContainer.cs` | Unmodified | [Graphics/Containers/OsuClickableContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/OsuClickableContainer.cs) |
| `Buttons/OsuGame.cs` | Adapted | [OsuGame.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/OsuGame.cs) |
| `Buttons/SamplePlaybackHelper.cs` | Unmodified | [Audio/SamplePlaybackHelper.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Audio/SamplePlaybackHelper.cs) |
| `Buttons/ShearedButton.cs` | Unmodified | [Graphics/UserInterface/ShearedButton.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/ShearedButton.cs) |
| `Buttons/ShearedButtonWithIcon.cs` | Unmodified | [Graphics/UserInterface/ShearedButtonWithIcon.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/ShearedButtonWithIcon.cs) |
| `Graphics/ConstrainedIconContainer.cs` | Unmodified | [Graphics/Containers/ConstrainedIconContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/ConstrainedIconContainer.cs) |
| `Graphics/InputBlockingContainer.cs` | Unmodified | [Graphics/InputBlockingContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/InputBlockingContainer.cs) |
| `Graphics/OsuColour.cs` | Adapted | [Graphics/OsuColour.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/OsuColour.cs) |
| `Graphics/OsuFont.cs` | Adapted | [Graphics/OsuFont.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/OsuFont.cs) |
| `Graphics/OsuSpriteText.cs` | Unmodified | [Graphics/Sprites/OsuSpriteText.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Sprites/OsuSpriteText.cs) |
| `Graphics/ShearAligningWrapper.cs` | Unmodified | [Graphics/Containers/ShearAligningWrapper.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/ShearAligningWrapper.cs) |
| `Graphics/TruncatingSpriteText.cs` | Unmodified | [Graphics/Sprites/TruncatingSpriteText.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Sprites/TruncatingSpriteText.cs) |
| `Lyrics/HeaderButton.cs` | Unmodified | [Overlays/Comments/HeaderButton.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Comments/HeaderButton.cs) |
| `Lyrics/INamedOverlayComponent.cs` | Unmodified | [Overlays/INamedOverlayComponent.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/INamedOverlayComponent.cs) |
| `Lyrics/OsuHoverContainer.cs` | Unmodified | [Graphics/Containers/OsuHoverContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/OsuHoverContainer.cs) |
| `Lyrics/OverlayHeader.cs` | Adapted | [Overlays/OverlayHeader.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/OverlayHeader.cs) |
| `Lyrics/OverlayTitle.cs` | Unmodified | [Overlays/OverlayTitle.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/OverlayTitle.cs) |
| `MarqueeContainer.cs` | Unmodified | [Overlays/MarqueeContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/MarqueeContainer.cs) |
| `Menus/DrawableOsuMenuItem.cs` | Unmodified | [Graphics/UserInterface/DrawableOsuMenuItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/DrawableOsuMenuItem.cs) |
| `Menus/DrawableStatefulMenuItem.cs` | Unmodified | [Graphics/UserInterface/DrawableStatefulMenuItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/DrawableStatefulMenuItem.cs) |
| `Menus/MenuItemType.cs` | Unmodified | [Graphics/UserInterface/MenuItemType.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/MenuItemType.cs) |
| `Menus/OsuContextMenu.cs` | Unmodified | [Graphics/UserInterface/OsuContextMenu.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuContextMenu.cs) |
| `Menus/OsuContextMenuContainer.cs` | Unmodified | [Graphics/Cursor/OsuContextMenuContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Cursor/OsuContextMenuContainer.cs) |
| `Menus/OsuMenu.cs` | Unmodified | [Graphics/UserInterface/OsuMenu.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuMenu.cs) |
| `Menus/OsuMenuItem.cs` | Unmodified | [Graphics/UserInterface/OsuMenuItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuMenuItem.cs) |
| `Menus/OsuMenuItemSpacer.cs` | Unmodified | [Graphics/UserInterface/OsuMenuItemSpacer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuMenuItemSpacer.cs) |
| `Menus/OsuMenuSamples.cs` | Adapted | [Graphics/UserInterface/OsuMenuSamples.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuMenuSamples.cs) |
| `Menus/StatefulMenuItem.cs` | Unmodified | [Graphics/UserInterface/StatefulMenuItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/StatefulMenuItem.cs) |
| `Music/IconButton.cs` | Unmodified | [Graphics/UserInterface/IconButton.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/IconButton.cs) |
| `Music/NowPlayingOverlay.cs` | Adapted | [Overlays/NowPlayingOverlay.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/NowPlayingOverlay.cs) |
| `Music/OsuTextFlowContainer.cs` | Unmodified | [Graphics/Containers/OsuTextFlowContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/OsuTextFlowContainer.cs) |
| `Music/Playlist.cs` | Adapted | [Overlays/Music/Playlist.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Music/Playlist.cs) |
| `Music/PlaylistItem.cs` | Adapted | [Overlays/Music/PlaylistItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Music/PlaylistItem.cs) |
| `Music/PlaylistOverlay.cs` | Adapted | [Overlays/Music/PlaylistOverlay.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Music/PlaylistOverlay.cs) |
| `Music/ProgressBar.cs` | Unmodified | [Graphics/UserInterface/ProgressBar.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/ProgressBar.cs) |
| `Music/SectionHeader.cs` | Unmodified | [Graphics/UserInterface/SectionHeader.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/SectionHeader.cs) |
| `OsuScrollContainer.cs` | Unmodified | [Graphics/Containers/OsuScrollContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/OsuScrollContainer.cs) |
| `OsuTooltipContainer.cs` | Unmodified | [Graphics/Cursor/OsuTooltipContainer.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Cursor/OsuTooltipContainer.cs) |
| `OverlayColourProvider.cs` | Unmodified | [Overlays/OverlayColourProvider.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/OverlayColourProvider.cs) |
| `OverlayColourScheme.cs` | Unmodified | [Overlays/OverlayColourScheme.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/OverlayColourScheme.cs) |
| `Search/BasicSearchTextBox.cs` | Unmodified | [Graphics/UserInterface/BasicSearchTextBox.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/BasicSearchTextBox.cs) |
| `Search/BeatmapSearchFilterRow.cs` | Unmodified | [Overlays/BeatmapListing/BeatmapSearchFilterRow.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/BeatmapListing/BeatmapSearchFilterRow.cs) |
| `Search/FilterTabItem.cs` | Adapted | [Overlays/BeatmapListing/FilterTabItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/BeatmapListing/FilterTabItem.cs) |
| `Search/FocusedTextBox.cs` | Unmodified | [Graphics/UserInterface/FocusedTextBox.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/FocusedTextBox.cs) |
| `Search/OsuTextBox.cs` | Adapted | [Graphics/UserInterface/OsuTextBox.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/OsuTextBox.cs) |
| `Search/SearchTextBox.cs` | Adapted | [Graphics/UserInterface/SearchTextBox.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/SearchTextBox.cs) |
| `Select/CarouselGeometry.cs` | Adapted | [Graphics/Carousel/Carousel.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Carousel/Carousel.cs) |
| `Select/CarouselItem.cs` | Unmodified | [Graphics/Carousel/CarouselItem.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Carousel/CarouselItem.cs) |
| `Select/ICarouselPanel.cs` | Unmodified | [Graphics/Carousel/ICarouselPanel.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Carousel/ICarouselPanel.cs) |
| `Select/Panel.cs` | Adapted | [Screens/Select/Panel.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/Panel.cs) |
| `Select/PanelBeatmapSet.cs` | Adapted | [Screens/Select/PanelBeatmapSet.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/PanelBeatmapSet.cs) |
| `Select/PanelGroup.cs` | Adapted | [Screens/Select/PanelGroup.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/PanelGroup.cs) |
| `Select/PanelSetBackground.cs` | Adapted | [Screens/Select/PanelSetBackground.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/PanelSetBackground.cs) |
| `Select/TriangleBorderData.cs` | Unmodified | [Graphics/Backgrounds/TriangleBorderData.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Backgrounds/TriangleBorderData.cs) |
| `Select/TrianglesV2.cs` | Unmodified | [Graphics/Backgrounds/TrianglesV2.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Backgrounds/TrianglesV2.cs) |
| `Toolbar/AnalogClockDisplay.cs` | Unmodified | [Overlays/Toolbar/AnalogClockDisplay.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/AnalogClockDisplay.cs) |
| `Toolbar/ClockDisplay.cs` | Unmodified | [Overlays/Toolbar/ClockDisplay.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/ClockDisplay.cs) |
| `Toolbar/HotkeyDisplay.cs` | Adapted | [Graphics/UserInterface/HotkeyDisplay.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/HotkeyDisplay.cs) |
| `Toolbar/Toolbar.cs` | Adapted | [Overlays/Toolbar/Toolbar.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/Toolbar.cs) |
| `Toolbar/ToolbarButton.cs` | Adapted | [Overlays/Toolbar/ToolbarButton.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/ToolbarButton.cs) |
| `Wedge/BackgroundReveal.cs` | Adapted | [Screens/Select/SongSelect.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/SongSelect.cs) |
| `Wedge/BeatmapTitleWedge.Statistic.cs` | Adapted | [Screens/Select/BeatmapTitleWedge.Statistic.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/BeatmapTitleWedge.Statistic.cs) |
| `Wedge/BeatmapTitleWedge.cs` | Adapted | [Screens/Select/BeatmapTitleWedge.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/BeatmapTitleWedge.cs) |
| `Wedge/SourcePill.cs` | Adapted | [Beatmaps/Drawables/BeatmapSetOnlineStatusPill.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Beatmaps/Drawables/BeatmapSetOnlineStatusPill.cs) |
| `Wedge/WedgeBackground.cs` | Unmodified | [Screens/Select/WedgeBackground.cs](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/WedgeBackground.cs) |

## Published package inventory

- Microsoft.NETCore.App.Runtime.win-x64 10.0.15 · [NuGet package](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.win-x64/10.0.15) · [Upstream source](https://github.com/dotnet/dotnet)
- FFmpeg.AutoGen 4.3.0.1 · [NuGet package](https://www.nuget.org/packages/FFmpeg.AutoGen/4.3.0.1) · [Upstream source](https://github.com/Ruslan-B/FFmpeg.AutoGen)
- HidSharpCore 1.3.0 · [NuGet package](https://www.nuget.org/packages/HidSharpCore/1.3.0) · [Upstream source](https://github.com/OpenTabletDriver/HIDSharpCore)
- JetBrains.Annotations 2026.2.0 · [NuGet package](https://www.nuget.org/packages/JetBrains.Annotations/2026.2.0) · [Upstream source](https://github.com/JetBrains/JetBrains.Annotations)
- Markdig 0.23.0 · [NuGet package](https://www.nuget.org/packages/Markdig/0.23.0) · [Upstream source](https://github.com/xoofx/markdig)
- Microsoft.Diagnostics.NETCore.Client 0.2.61701 · [NuGet package](https://www.nuget.org/packages/Microsoft.Diagnostics.NETCore.Client/0.2.61701) · [Upstream source](https://github.com/dotnet/diagnostics)
- Microsoft.Diagnostics.Runtime 2.0.161401 · [NuGet package](https://www.nuget.org/packages/Microsoft.Diagnostics.Runtime/2.0.161401) · [Upstream source](https://github.com/Microsoft/clrmd)
- Microsoft.Extensions.DependencyInjection 10.0.1 · [NuGet package](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection/10.0.1) · [Upstream source](https://github.com/dotnet/dotnet)
- Microsoft.Extensions.DependencyInjection.Abstractions 10.0.1 · [NuGet package](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection.Abstractions/10.0.1) · [Upstream source](https://github.com/dotnet/dotnet)
- Microsoft.Extensions.ObjectPool 10.0.11 · [NuGet package](https://www.nuget.org/packages/Microsoft.Extensions.ObjectPool/10.0.11) · [Upstream source](https://github.com/dotnet/dotnet)
- Newtonsoft.Json 13.0.4 · [NuGet package](https://www.nuget.org/packages/Newtonsoft.Json/13.0.4) · [Upstream source](https://github.com/JamesNK/Newtonsoft.Json)
- NUnit 4.6.1 · [NuGet package](https://www.nuget.org/packages/NUnit/4.6.1) · [Upstream source](https://github.com/nunit/nunit)
- OpenTabletDriver 0.6.8.1 · [NuGet package](https://www.nuget.org/packages/OpenTabletDriver/0.6.8.1) · [Upstream source](https://github.com/OpenTabletDriver/OpenTabletDriver)
- OpenTabletDriver.Configurations 0.6.8.1 · [NuGet package](https://www.nuget.org/packages/OpenTabletDriver.Configurations/0.6.8.1) · [Upstream source](https://github.com/OpenTabletDriver/OpenTabletDriver)
- OpenTabletDriver.Native 0.6.8.1 · [NuGet package](https://www.nuget.org/packages/OpenTabletDriver.Native/0.6.8.1) · [Upstream source](https://github.com/OpenTabletDriver/OpenTabletDriver)
- OpenTabletDriver.Plugin 0.6.8.1 · [NuGet package](https://www.nuget.org/packages/OpenTabletDriver.Plugin/0.6.8.1) · [Upstream source](https://github.com/OpenTabletDriver/OpenTabletDriver)
- ppy.managed-midi 1.10.2 · [NuGet package](https://www.nuget.org/packages/ppy.managed-midi/1.10.2) · [Upstream source](https://github.com/atsushieno/managed-midi)
- ppy.ManagedBass 2022.1216.0 · [NuGet package](https://www.nuget.org/packages/ppy.ManagedBass/2022.1216.0) · [Upstream source](https://github.com/ManagedBass/ManagedBass)
- ppy.ManagedBass.Fx 2022.1216.0 · [NuGet package](https://www.nuget.org/packages/ppy.ManagedBass.Fx/2022.1216.0) · [Upstream source](https://github.com/ManagedBass/ManagedBass)
- ppy.ManagedBass.Mix 2022.1216.0 · [NuGet package](https://www.nuget.org/packages/ppy.ManagedBass.Mix/2022.1216.0) · [Upstream source](https://github.com/ManagedBass/ManagedBass)
- ppy.ManagedBass.Wasapi 2022.1216.0 · [NuGet package](https://www.nuget.org/packages/ppy.ManagedBass.Wasapi/2022.1216.0) · [Upstream source](https://github.com/ManagedBass/ManagedBass)
- ppy.osu.Framework 2026.1203.0 · [NuGet package](https://www.nuget.org/packages/ppy.osu.Framework/2026.1203.0) · [Upstream source](https://github.com/ppy/osu-framework)
- ppy.osu.Framework.NativeLibs 2026.1113.0-nativelibs · [NuGet package](https://www.nuget.org/packages/ppy.osu.Framework.NativeLibs/2026.1113.0-nativelibs) · [Upstream source](https://github.com/ppy/osu-framework)
- ppy.osuTK.NS20 1.0.211 · [NuGet package](https://www.nuget.org/packages/ppy.osuTK.NS20/1.0.211) · [Upstream source](https://github.com/ppy/opentk)
- ppy.SDL2-CS 1.0.741-alpha · [NuGet package](https://www.nuget.org/packages/ppy.SDL2-CS/1.0.741-alpha) · [Upstream source](https://github.com/ppy/SDL2-CS)
- ppy.SDL3-CS 2026.1002.1 · [NuGet package](https://www.nuget.org/packages/ppy.SDL3-CS/2026.1002.1) · [Upstream source](https://github.com/ppy/SDL3-CS)
- ppy.Veldrid 4.9.69-ga405fe8484 · [NuGet package](https://www.nuget.org/packages/ppy.Veldrid/4.9.69-ga405fe8484) · [Upstream source](https://github.com/ppy/veldrid)
- ppy.Veldrid.MetalBindings 4.9.69-ga405fe8484 · [NuGet package](https://www.nuget.org/packages/ppy.Veldrid.MetalBindings/4.9.69-ga405fe8484) · [Upstream source](https://github.com/ppy/veldrid)
- ppy.Veldrid.OpenGLBindings 4.9.69-ga405fe8484 · [NuGet package](https://www.nuget.org/packages/ppy.Veldrid.OpenGLBindings/4.9.69-ga405fe8484) · [Upstream source](https://github.com/ppy/veldrid)
- ppy.Veldrid.SPIRV 1.0.15-g5911265ec3 · [NuGet package](https://www.nuget.org/packages/ppy.Veldrid.SPIRV/1.0.15-g5911265ec3) · [Upstream source](https://github.com/mellinoe/veldrid-spirv)
- ppy.Vk 1.0.26 · [NuGet package](https://www.nuget.org/packages/ppy.Vk/1.0.26) · [Upstream source](https://github.com/mellinoe/vk)
- SharpFNT 2.0.0 · [NuGet package](https://www.nuget.org/packages/SharpFNT/2.0.0) · [Upstream source](https://github.com/AuroraBertaOldham/SharpFNT)
- SharpGen.Runtime 2.0.0-beta.13 · [NuGet package](https://www.nuget.org/packages/SharpGen.Runtime/2.0.0-beta.13) · [Upstream source](https://github.com/SharpGenTools/SharpGenTools)
- SharpGen.Runtime.COM 2.0.0-beta.13 · [NuGet package](https://www.nuget.org/packages/SharpGen.Runtime.COM/2.0.0-beta.13) · [Upstream source](https://github.com/SharpGenTools/SharpGenTools)
- SixLabors.ImageSharp 3.2.1 · [NuGet package](https://www.nuget.org/packages/SixLabors.ImageSharp/3.2.1) · [Upstream source](https://github.com/SixLabors/ImageSharp)
- StbiSharp 1.2.3 · [NuGet package](https://www.nuget.org/packages/StbiSharp/1.2.3) · [Upstream source](https://github.com/tom94/stbi-sharp)
- System.Numerics.Tensors 10.0.11 · [NuGet package](https://www.nuget.org/packages/System.Numerics.Tensors/10.0.11) · [Upstream source](https://github.com/dotnet/dotnet)
- Vortice.D3DCompiler 2.4.2 · [NuGet package](https://www.nuget.org/packages/Vortice.D3DCompiler/2.4.2) · [Upstream source](https://github.com/amerkoleci/Vortice.Windows)
- Vortice.Direct3D11 2.4.2 · [NuGet package](https://www.nuget.org/packages/Vortice.Direct3D11/2.4.2) · [Upstream source](https://github.com/amerkoleci/Vortice.Windows)
- Vortice.DirectX 2.4.2 · [NuGet package](https://www.nuget.org/packages/Vortice.DirectX/2.4.2) · [Upstream source](https://github.com/amerkoleci/Vortice.Windows)
- Vortice.DXGI 2.4.2 · [NuGet package](https://www.nuget.org/packages/Vortice.DXGI/2.4.2) · [Upstream source](https://github.com/amerkoleci/Vortice.Windows)
- Vortice.Mathematics 1.4.25 · [NuGet package](https://www.nuget.org/packages/Vortice.Mathematics/1.4.25) · [Upstream source](https://github.com/amerkoleci/Vortice.Mathematics)
- Microsoft.WindowsDesktop.App.Runtime.win-x64 10.0.15 · [NuGet package](https://www.nuget.org/packages/Microsoft.WindowsDesktop.App.Runtime.win-x64/10.0.15) · [Upstream source](https://github.com/dotnet/dotnet)
- Microsoft.Web.WebView2 1.0.4370.26 · [NuGet package](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26)

## Maintenance check (4 December 2026)

Candy directly references ppy.osu.Framework 2026.1203.0 and Microsoft.Web.WebView2 1.0.4370.26. The NuGet indexes listed these as the current stable versions at the time of packaging. GitHub reported recent pushes to osu!framework on 3 December and Microsoft's WebView2Feedback repository on 27 November. Microsoft distributes the SDK and its runtime separately.

osu!framework determines the older transitive library versions in the inventory. Their declared source repositories were checked for archive status. Several showed infrequent activity, including SharpFNT (last push June 2021), ppy/opentk (December 2022), mellinoe/vk (March 2023), SharpGenTools and ppy/SDL2-CS (February 2025). These remain dependencies of the current framework release. A repository push describes repository activity and does not guarantee maintenance of a specific NuGet version.
