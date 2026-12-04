# Third-party software in Candy

Candy.Desktop uses osu!framework and its native libraries. Candy.Web uses the Microsoft Edge WebView2 SDK. The redistributable runtime files and third-party code keep their respective licenses. Upstream notices are included in the licenses directory.

- osu!framework is MIT licensed. Its BASS audio engine has separate Un4seen terms. BASS is free for noncommercial use by a noncommercial entity without monetisation. Other uses require the applicable platform license. The BASS add-ons also carry their own terms. [Un4seen licensing](https://www.un4seen.com/bass.html#license)
- The Windows native libraries include FFmpeg 4.3.3 as separate, replaceable DLLs. Their embedded license string specifies LGPL 2.1 or later. [FFmpeg 4.3.3 source](https://ffmpeg.org/releases/ffmpeg-4.3.3.tar.xz)
- OpenTabletDriver is linked as separate assemblies and licensed under LGPL 3.0 or later. [Source for release v0.6.8.1](https://github.com/OpenTabletDriver/OpenTabletDriver/tree/v0.6.8.1)
- osu!framework's transitive dependency SixLabors.ImageSharp is used under Apache License 2.0 under section 2 of the upstream split license. Candy pins the framework's 3.x dependency to 3.2.1. [ImageSharp license](https://github.com/SixLabors/ImageSharp/blob/v3.2.1/LICENSE)
- The packaged .NET runtime and Windows Desktop runtime carry their own licenses. The app requires the separately distributed Microsoft Edge WebView2 Evergreen Runtime to play YouTube Music. [Microsoft runtime downloads](https://developer.microsoft.com/microsoft-edge/webview2/#download-section)
- Barlow Condensed, Inter and Noto fonts retain their accompanying font notices. The notice files for osu!framework's own fonts are included as well.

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
