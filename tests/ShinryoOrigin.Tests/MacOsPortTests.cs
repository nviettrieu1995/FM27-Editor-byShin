using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Desktop;
using ShinryoOrigin.Desktop.Theme;
using ShinryoOrigin.Desktop.Views;

namespace ShinryoOrigin.Tests;

[Collection("DesktopGlobalState")]
public sealed class MacOsPortTests
{
    [Fact]
    public void MacOsMachKernelStructsMatchExactApple64BitAbiSizes()
    {
        Assert.Equal(36, Marshal.SizeOf<MacOsMemoryChannel.VmRegionBasicInfoData64>());
        Assert.Equal(20, Marshal.SizeOf<MacOsMemoryChannel.TaskDyldInfo>());
    }

    [Fact]
    public void MacOsProcessAndModuleMatchersRecognizeFm27AndRejectNoise()
    {
        Assert.True(MacOsMemoryChannel.IsMacFootballManagerProcessPath("/Users/alex/Library/Application Support/Steam/steamapps/common/Football Manager 27/fm.app/Contents/MacOS/fm"));
        Assert.True(MacOsMemoryChannel.IsMacFootballManagerProcessPath("/Applications/Football Manager 27 Touch.app/Contents/MacOS/Football Manager 27 Touch"));
        Assert.False(MacOsMemoryChannel.IsMacFootballManagerProcessPath("/Applications/Safari.app/Contents/MacOS/Safari"));
        Assert.False(MacOsMemoryChannel.IsMacFootballManagerProcessPath(""));

        Assert.True(MacOsMemoryChannel.IsTargetModuleMatch("/Users/alex/fm.app/Contents/PlugIns/game_plugin.bundle/Contents/MacOS/game_plugin", "game_plugin"));
        Assert.True(MacOsMemoryChannel.IsTargetModuleMatch("/Users/alex/fm.app/Contents/Frameworks/GameAssembly.dylib", "game_plugin"));
        Assert.False(MacOsMemoryChannel.IsTargetModuleMatch("/usr/lib/libSystem.B.dylib", "game_plugin"));
    }

    [Fact]
    public void MachO64ReaderParsesSectionsUuidAndProtectionsAccurately()
    {
        const ulong baseAddr = 0x1_0000_0000UL;
        using var mem = BuildSyntheticMachO64Module(baseAddr, includePersonTable: false, out _);

        var sections = Fm27RuntimeScanner.ReadPeSections(mem);
        Assert.Contains(sections, s => s.Name == "__text" && s.VirtualAddress == 0x1000 && s.VirtualSize == 0x200);
        Assert.Contains(sections, s => s.Name == "__cstring" && s.VirtualAddress == 0x1200 && Fm27RuntimeScanner.IsReadOnlyDataSection(s));
        Assert.Contains(sections, s => s.Name == "__const" && s.VirtualAddress == 0x2000 && Fm27RuntimeScanner.IsReadOnlyDataSection(s));
        Assert.Contains(sections, s => s.Name == "__data" && s.VirtualAddress == 0x3000 && Fm27RuntimeScanner.IsWritableDataSection(s));

        uint stamp = Fm27RuntimeScanner.ReadMachOUuidFingerprint(mem);
        Assert.Equal(0x11223344u ^ 0x55667788u ^ 0x99AABBCBu ^ 0xDDEEFF00u, stamp);
    }

    [Fact]
    public void ItaniumAbiRttiAndVtableScannerDiscoversClassesSubobjectsAndVectors()
    {
        const ulong baseAddr = 0x1_0000_0000UL;
        using var mem = BuildSyntheticMachO64Module(baseAddr, includePersonTable: false, out ulong expectedVtableRva);

        var sections = Fm27RuntimeScanner.ReadPeSections(mem);
        var descriptors = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(mem, sections, ["PLAYER"]);
        Assert.Single(descriptors);
        Assert.Equal("N2SI11GAME_PLAYERE", descriptors[0].MangledName);

        var vtables = Fm27RuntimeScanner.ResolveVtablesFromRtti(mem, sections, descriptors);
        Assert.Single(vtables);
        Assert.Equal((uint)expectedVtableRva, vtables[0].VtableRva);
        Assert.Equal(0u, vtables[0].SubobjectOffset);

        var vectors = Fm27RuntimeScanner.DiscoverStaticPointerVectors(mem, sections, vtables.Select(v => v.VtableAddress).ToHashSet());
        var hit = Assert.Single(vectors);
        Assert.Equal(0x3010u, hit.RootRva);
        Assert.Equal(3, hit.ElementCount);
        Assert.Equal((uint)expectedVtableRva, hit.FirstObjectVtableRva);
    }

    [Fact]
    public void ItaniumTemplateRttiAndAutoCalibratorResolvesDatabaseTablesAndClasses()
    {
        const ulong baseAddr = 0x1_0000_0000UL;
        using var mem = BuildSyntheticMachO64Module(baseAddr, includePersonTable: true, out ulong playerVtableRva);

        var report = Fm27AutoCalibrator.CalibrateFromChannel(mem);
        Assert.Contains(report.TypeDescriptors, d => d.MangledName == "N2db14DATABASE_TABLEINS_6PERSONEEE");
        Assert.Contains(report.TypeDescriptors, d => d.MangledName == "N2db13ACTUAL_PLAYERE");

        var root = JsonNode.Parse(report.GeneratedProfileJson)!.AsObject();
        var build = root["builds"]!.AsArray()[0]!.AsObject();
        Assert.Equal("0x3020", build["personTableRva"]!.GetValue<string>());
        Assert.Contains($"0x{playerVtableRva:X}", build["playerVtables"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public void MediaAssetResolverEnumeratesRootsSafelyWithoutThrowing()
    {
        string tempParent = Path.Combine(Path.GetTempPath(), $"shinryo-gfx-{Guid.NewGuid():N}");
        string tempGfx = Path.Combine(tempParent, "graphics");
        Directory.CreateDirectory(tempGfx);
        string? prevCustom = MediaAssetResolver.CustomDirectory;
        bool prevAuto = MediaAssetResolver.AutoDetectSystemRoots;
        try
        {
            MediaAssetResolver.AutoDetectSystemRoots = false;
            MediaAssetResolver.SetCustomDirectory(tempGfx);
            var roots = MediaAssetResolver.SearchRoots();
            string resolvedExpected = File.ResolveLinkTarget(tempGfx, returnFinalTarget: true)?.FullName ?? Path.GetFullPath(tempGfx);
            Assert.Contains(roots, r =>
                string.Equals(r, resolvedExpected, StringComparison.OrdinalIgnoreCase)
                || string.Equals(r.TrimEnd(Path.DirectorySeparatorChar), tempGfx.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                || r.EndsWith(Path.Combine(Path.GetFileName(tempParent), "graphics"), StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            MediaAssetResolver.SetCustomDirectory(prevCustom);
            MediaAssetResolver.AutoDetectSystemRoots = prevAuto;
            if (Directory.Exists(tempParent)) Directory.Delete(tempParent, recursive: true);
        }
    }

    [Fact]
    public void MediaAssetResolverNormalizesWindowsBackslashesInConfigXml()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"shinryo-bs-{Guid.NewGuid():N}");
        string fm27Gfx = Path.Combine(tempRoot, "Football Manager 27", "graphics");
        string clubsDir = Path.Combine(fm27Gfx, "clubs");
        Directory.CreateDirectory(clubsDir);
        try
        {
            MediaAssetResolver.AutoDetectSystemRoots = false;
            HeadlessDispatcher.Run(() =>
            {
                using (var bmp = new RenderTargetBitmap(new PixelSize(12, 12), new Vector(96, 96)))
                    bmp.Save(Path.Combine(clubsDir, "2027.png"));

                File.WriteAllText(Path.Combine(fm27Gfx, "Config.xml"), """
                    <record>
                      <list id="maps">
                        <record from="clubs\2027" to="graphics/pictures/club/2027/logo"/>
                      </list>
                    </record>
                    """);

                MediaAssetResolver.SetCustomDirectory(fm27Gfx);
                MediaAssetResolver.EnsureIndexedSynchronously();
                var logo = MediaAssetResolver.TryLoadClubLogo(2027);
                Assert.NotNull(logo);
                Assert.Equal(12, logo!.PixelSize.Width);
            });
        }
        finally
        {
            MediaAssetResolver.AutoDetectSystemRoots = true;
            MediaAssetResolver.SetCustomDirectory(null);
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void MediaAssetResolverIndexesNestedConfigsViaDirBfsAndDeduplicatesRoots()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"shinryo-bfs-{Guid.NewGuid():N}");
        string gfxRoot = Path.Combine(tempRoot, "graphics");
        string tcmClubsDir = Path.Combine(gfxRoot, "Megapack TCM27", "Men", "Europe", "Italy", "Clubs");
        string df11Dir = Path.Combine(gfxRoot, "faces", "DF11 Classic");
        Directory.CreateDirectory(tcmClubsDir);
        Directory.CreateDirectory(df11Dir);

        try
        {
            MediaAssetResolver.AutoDetectSystemRoots = false;
            HeadlessDispatcher.Run(() =>
            {
                using (var clubBmp = new RenderTargetBitmap(new PixelSize(14, 14), new Vector(96, 96)))
                    clubBmp.Save(Path.Combine(tcmClubsDir, "TCM1_1099.png"));
                using (var faceBmp = new RenderTargetBitmap(new PixelSize(16, 16), new Vector(96, 96)))
                    faceBmp.Save(Path.Combine(df11Dir, "28115000.png"));

                File.WriteAllText(Path.Combine(tcmClubsDir, "config.xml"), """
                    <record>
                      <list id="maps">
                        <record from="TCM1_1099" to="graphics/pictures/club/1099/logo"/>
                      </list>
                    </record>
                    """);
                File.WriteAllText(Path.Combine(df11Dir, "config.xml"), """
                    <record>
                      <list id="maps">
                        <record from="28115000" to="graphics/pictures/person/28115000/portrait"/>
                      </list>
                    </record>
                    """);

                MediaAssetResolver.SetCustomDirectory(gfxRoot);
                MediaAssetResolver.EnsureIndexedSynchronously();
                Assert.Equal(2, MediaAssetResolver.IndexedConfigCount);

                var clubLogo = MediaAssetResolver.TryLoadClubLogo(1099);
                var playerFace = MediaAssetResolver.TryLoadFace(28115000);
                Assert.NotNull(clubLogo);
                Assert.NotNull(playerFace);
                Assert.Equal(14, clubLogo!.PixelSize.Width);
                Assert.Equal(16, playerFace!.PixelSize.Width);
            });
        }
        finally
        {
            MediaAssetResolver.AutoDetectSystemRoots = true;
            MediaAssetResolver.SetCustomDirectory(null);
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ShiftZTriggersRedoCleanlyInMainShellWindow()
    {
        HeadlessDispatcher.Run(() =>
        {
            var state = new WorkspaceState(SandboxWorldGenerator.Create());
            state.Preferences.LanguageChosen = true;
            state.Preferences.OnboardingCompleted = true;
            state.Preferences.PersistToDisk = false;

            var shell = new MainShellWindow(state, suppressAutoOnboarding: true, autoConnectLive: false)
            {
                Width = 1280,
                Height = 820,
            };
            shell.Show();

            int ca = 140;
            state.Ledger.Record(0x100000, TransactionLedger.Int16Bytes(140), TransactionLedger.Int16Bytes(180), "CA -> 180",
                onUndo: () => ca = 140, onRedo: () => ca = 180);
            ca = 180;

            var mod = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
            shell.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent,
                Key = Key.Z,
                KeyModifiers = mod,
                Source = shell,
            });
            Assert.Equal(140, ca);
            Assert.True(state.Ledger.CanRedo);

            // Alt+modifier must NOT trigger shortcut
            shell.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent,
                Key = Key.Z,
                KeyModifiers = mod | KeyModifiers.Shift | KeyModifiers.Alt,
                Source = shell,
            });
            Assert.Equal(140, ca);

            // Mod+Shift+Z must perform Redo (standard macOS & desktop shortcut)
            shell.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent,
                Key = Key.Z,
                KeyModifiers = mod | KeyModifiers.Shift,
                Source = shell,
            });
            Assert.Equal(180, ca);
            Assert.True(state.Ledger.CanUndo);
            Assert.False(state.Ledger.CanRedo);

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void MachOItaniumDiscoveryIgnoresStrayMsvcStringsAndParsesLibcppTemplates()
    {
        const ulong baseAddr = 0x1_0000_0000UL;
        byte[] img = new byte[0x5000];
        using var mem = new SyntheticMemoryChannel(baseAddr, (uint)img.Length, 0xCAFEBABE, "game_plugin");

        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x00, 4), 0xFEEDFACFu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x04, 4), 0x0100000Cu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x10, 4), 3u);

        int c = 32;
        void WriteSegment64(string segName, ulong vmaddr, ulong vmsize, int initprot, params (string Sect, ulong Addr, ulong Size)[] sects)
        {
            uint cmdSize = (uint)(72 + sects.Length * 80);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c, 4), 0x19u);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 4, 4), cmdSize);
            Encoding.ASCII.GetBytes(segName, img.AsSpan(c + 8, Math.Min(16, segName.Length)));
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(c + 24, 8), vmaddr);
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(c + 32, 8), vmsize);
            BinaryPrimitives.WriteInt32LittleEndian(img.AsSpan(c + 60, 4), initprot);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 64, 4), (uint)sects.Length);
            int sOff = c + 72;
            foreach (var (sName, sAddr, sSize) in sects)
            {
                Encoding.ASCII.GetBytes(sName, img.AsSpan(sOff, Math.Min(16, sName.Length)));
                Encoding.ASCII.GetBytes(segName, img.AsSpan(sOff + 16, Math.Min(16, segName.Length)));
                BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(sOff + 32, 8), sAddr);
                BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(sOff + 40, 8), sSize);
                sOff += 80;
            }
            c += (int)cmdSize;
        }

        WriteSegment64("__TEXT", baseAddr, 0x2000, 0x05,
            ("__text", baseAddr + 0x1000, 0x200),
            ("__cstring", baseAddr + 0x1200, 0x600));
        WriteSegment64("__DATA_CONST", baseAddr + 0x2000, 0x1000, 0x03,
            ("__const", baseAddr + 0x2000, 0x600));
        WriteSegment64("__DATA", baseAddr + 0x3000, 0x1000, 0x03,
            ("__data", baseAddr + 0x3000, 0x400));
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x14, 4), (uint)(c - 32));

        // Plant a stray MSVC ".?AV" debug literal in __cstring that would break naive fallback detection
        Encoding.ASCII.GetBytes(".?AVSTRAY_DEBUG_PLAYER@@\0").CopyTo(img.AsSpan(0x1210));

        // Real Itanium Clang/libc++ RTTI symbols (nested std St3__1, ABI tag B8ne180100, D* builtin Dn, variadic J...E)
        Encoding.ASCII.GetBytes("N2db14DATABASE_TABLEINS_6PERSONENSt3__19allocatorIS1_EEEE\0").CopyTo(img.AsSpan(0x1260));
        Encoding.ASCII.GetBytes("N2db11WRAPPER_TAGINS_14DATABASE_TABLEINS_6PERSONEEEEE\0").CopyTo(img.AsSpan(0x1300));
        Encoding.ASCII.GetBytes("St9exception\0").CopyTo(img.AsSpan(0x1360));
        Encoding.ASCII.GetBytes("12basic_stringB8ne180100IDnJEE\0").CopyTo(img.AsSpan(0x1390));

        // Bind std::type_info entries in __const
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2028, 8), baseAddr + 0x1260); // ti @ 0x2020
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2048, 8), baseAddr + 0x1300); // ti @ 0x2040
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2068, 8), baseAddr + 0x1360); // ti @ 0x2060
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2088, 8), baseAddr + 0x1390); // ti @ 0x2080

        // Vtable for real PERSON table @ 0x2110 and fake outer wrapper @ 0x2150
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2108, 8), baseAddr + 0x2020);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2148, 8), baseAddr + 0x2040);

        mem.AllocateRegion(baseAddr, img.Length);
        Assert.True(mem.TryWriteBytes(baseAddr, img));

        var sections = Fm27RuntimeScanner.ReadPeSections(mem);
        var descs = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(mem, sections);
        Assert.Contains(descs, d => d.MangledName == "N2db14DATABASE_TABLEINS_6PERSONENSt3__19allocatorIS1_EEEE");
        Assert.Contains(descs, d => d.MangledName == "St9exception");
        Assert.Contains(descs, d => d.MangledName == "12basic_stringB8ne180100IDnJEE");
        Assert.DoesNotContain(descs, d => d.MangledName.StartsWith(".?AV", StringComparison.Ordinal));

        // Verify outer-class anchor rejects WRAPPER_TAG<DATABASE_TABLE<PERSON>> as PERSON table
        ulong realTblVt = baseAddr + 0x2110;
        ulong fakeWrapperVt = baseAddr + 0x2150;
        ulong fakeInstAddr = 0x2_0000_5000UL;
        ulong realInstAddr = 0x2_0000_6000UL;
        Assert.True(mem.TryWriteBytes(baseAddr + 0x3010, BitConverter.GetBytes(fakeInstAddr)));
        Assert.True(mem.TryWriteBytes(baseAddr + 0x3020, BitConverter.GetBytes(realInstAddr)));

        mem.AllocateRegion(fakeInstAddr, 16);
        mem.TryWriteBytes(fakeInstAddr, BitConverter.GetBytes(fakeWrapperVt));
        mem.AllocateRegion(realInstAddr, 16);
        mem.TryWriteBytes(realInstAddr, BitConverter.GetBytes(realTblVt));

        var report = Fm27AutoCalibrator.CalibrateFromChannel(mem);
        var root = JsonNode.Parse(report.GeneratedProfileJson)!.AsObject();
        var build = root["builds"]!.AsArray()[0]!.AsObject();
        Assert.Equal("0x3020", build["personTableRva"]!.GetValue<string>());
    }

    [Fact]
    public void LibcppRbTreeLookupFindsActiveTacticNodeOnMachOMemory()
    {
        const ulong baseAddr = 0x1_0000_0000UL;
        using var mem = BuildSyntheticMachO64Module(baseAddr, includePersonTable: false, out _);
        var catalog = Fm27BuildCatalog.LoadDefault();
        var dummyProfile = catalog.LatestSteamOrDefault()
            ?? new Fm27BuildProfile("mac", "Local", "fm", 0, 0, 0, 0, 0, 0, 0, Array.Empty<uint>(), 0, 0, 0, 0, 0, 0, 0, 0, 0);
        using var session = new Fm27LiveSession(mem, catalog, dummyProfile);

        // libc++ std::__tree: mapAddr + 0x00 = __begin_node_, mapAddr + 0x08 = __end_node_ (root)
        ulong mapAddr = 0x2_0000_7000UL;
        ulong endNode = mapAddr + 8;
        ulong rootNode = 0x2_0000_7200UL;
        ulong leftNode = 0x2_0000_7400UL;
        ulong rightNode = 0x2_0000_7600UL;

        mem.AllocateRegion(mapAddr, 32);
        mem.AllocateRegion(rootNode, 48);
        mem.AllocateRegion(leftNode, 48);
        mem.AllocateRegion(rightNode, 48);

        ((IMemoryChannel)mem).WriteUInt64(mapAddr, leftNode);
        ((IMemoryChannel)mem).WriteUInt64(endNode, rootNode);

        // Root node (key 200): left=+0x00, right=+0x08, parent=+0x10, key=+0x20
        ((IMemoryChannel)mem).WriteUInt64(rootNode, leftNode);
        ((IMemoryChannel)mem).WriteUInt64(rootNode + 0x08, rightNode);
        ((IMemoryChannel)mem).WriteUInt64(rootNode + 0x10, endNode);
        ((IMemoryChannel)mem).WriteUInt32(rootNode + 0x20, 200u);

        // Left child (key 101)
        ((IMemoryChannel)mem).WriteUInt64(leftNode + 0x10, rootNode);
        ((IMemoryChannel)mem).WriteUInt32(leftNode + 0x20, 101u);

        // Right child (key 305)
        ((IMemoryChannel)mem).WriteUInt64(rightNode + 0x10, rootNode);
        ((IMemoryChannel)mem).WriteUInt32(rightNode + 0x20, 305u);

        Assert.Equal(leftNode, session.FindRbTreeNodeByKey(mapAddr, 101u));
        Assert.Equal(rightNode, session.FindRbTreeNodeByKey(mapAddr, 305u));
        Assert.Equal(0UL, session.FindRbTreeNodeByKey(mapAddr, 999u));
    }

    [Fact]
    public void CanonicalizeDirectoryPreservesRootAndHandlesNestedRootsCleanly()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"shinryo-canon-{Guid.NewGuid():N}");
        string paddedTarget = Path.Combine(tempRoot, "CustomPack");
        Directory.CreateDirectory(paddedTarget);
        string? prevCustom = MediaAssetResolver.CustomDirectory;
        bool prevAuto = MediaAssetResolver.AutoDetectSystemRoots;
        try
        {
            MediaAssetResolver.AutoDetectSystemRoots = false;
            MediaAssetResolver.SetCustomDirectory("   " + paddedTarget + Path.DirectorySeparatorChar + "   ");
            var roots = MediaAssetResolver.SearchRoots();
            string resolvedExpected = File.ResolveLinkTarget(paddedTarget, returnFinalTarget: true)?.FullName ?? Path.GetFullPath(paddedTarget);
            Assert.Contains(roots, r =>
                string.Equals(r, resolvedExpected, StringComparison.OrdinalIgnoreCase)
                || r.EndsWith(Path.Combine(Path.GetFileName(tempRoot), "CustomPack"), StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            MediaAssetResolver.SetCustomDirectory(prevCustom);
            MediaAssetResolver.AutoDetectSystemRoots = prevAuto;
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void LibcppRbTreeBinarySearchFindsKeyBeyond1024NodesAndRespectsModuleFormat()
    {
        // 1. Balanced libc++ std::__tree of 1,500 nodes: far-right keys (> 1,024 nodes) must resolve in O(log N) steps
        const ulong macBase = 0x1_0000_0000UL;
        using var macMem = BuildSyntheticMachO64Module(macBase, includePersonTable: false, out _);
        var catalog = Fm27BuildCatalog.LoadDefault();
        var dummyProfile = catalog.LatestSteamOrDefault()
            ?? new Fm27BuildProfile("mac", "Local", "fm", 0, 0, 0, 0, 0, 0, 0, Array.Empty<uint>(), 0, 0, 0, 0, 0, 0, 0, 0, 0);
        using var macSession = new Fm27LiveSession(macMem, catalog, dummyProfile);

        const int totalNodes = 1500;
        const ulong poolBase = 0x2_0001_0000UL;
        macMem.AllocateRegion(poolBase, totalNodes * 48);

        ulong NodeAddr(int oneBasedKey) => poolBase + (ulong)(oneBasedKey - 1) * 48UL;
        ulong BuildLibcppSubtree(int lo, int hi)
        {
            if (lo > hi) return 0;
            int mid = (lo + hi) / 2;
            ulong node = NodeAddr(mid);
            ulong left = BuildLibcppSubtree(lo, mid - 1);
            ulong right = BuildLibcppSubtree(mid + 1, hi);
            ((IMemoryChannel)macMem).WriteUInt64(node, left);
            ((IMemoryChannel)macMem).WriteUInt64(node + 0x08, right);
            ((IMemoryChannel)macMem).WriteUInt32(node + 0x20, (uint)mid);
            return node;
        }

        ulong mapAddr = 0x2_0000_8000UL;
        macMem.AllocateRegion(mapAddr, 32);
        ulong rootNode = BuildLibcppSubtree(1, totalNodes);
        ((IMemoryChannel)macMem).WriteUInt64(mapAddr, NodeAddr(1));
        ((IMemoryChannel)macMem).WriteUInt64(mapAddr + 8, rootNode);

        // Key 1498 is on the extreme rightmost spine — unreachable by depth-first left-first 1024-node brute-force cap
        Assert.Equal(NodeAddr(1498), macSession.FindRbTreeNodeByKey(mapAddr, 1498u));
        Assert.Equal(NodeAddr(1), macSession.FindRbTreeNodeByKey(mapAddr, 1u));
        Assert.Equal(0UL, macSession.FindRbTreeNodeByKey(mapAddr, 2000u));

        // 2. PE32+ ("MZ") module format dispatch uses MSVC _Tree layout (left=+0x00, right=+0x10, _Isnil=+0x19)
        const ulong peBase = 0x1_4000_0000UL;
        using var peMem = new SyntheticMemoryChannel(peBase, 0x2000, 0x11223344, "fm.exe");
        peMem.AllocateRegion(peBase, 0x2000);
        Assert.True(peMem.TryWriteBytes(peBase, [(byte)'M', (byte)'Z']));

        ulong peMap = 0x2_1000_0000UL;
        ulong peHead = 0x2_1000_0100UL;
        ulong peRoot = 0x2_1000_0200UL;
        ulong peRight = 0x2_1000_0300UL;
        peMem.AllocateRegion(peMap, 16);
        peMem.AllocateRegion(peHead, 64);
        peMem.AllocateRegion(peRoot, 64);
        peMem.AllocateRegion(peRight, 64);

        ((IMemoryChannel)peMem).WriteUInt64(peMap, peHead);
        ((IMemoryChannel)peMem).WriteUInt64(peHead + 8, peRoot);
        ((IMemoryChannel)peMem).WriteUInt64(peRoot + 0x10, peRight);
        ((IMemoryChannel)peMem).WriteUInt32(peRoot + 0x20, 50u);
        ((IMemoryChannel)peMem).WriteUInt32(peRight + 0x20, 900u);

        using var peSession = new Fm27LiveSession(peMem, catalog, dummyProfile);
        Assert.Equal(peRight, peSession.FindRbTreeNodeByKey(peMap, 900u));
    }

    [Fact]
    public void MacOsModulePriorityPrefersGamePluginOverGameAssembly()
    {
        string gameAsm = "/Applications/Football Manager 27.app/Contents/Frameworks/GameAssembly.dylib";
        string pluginBundle = "/Applications/Football Manager 27.app/Contents/PlugIns/game_plugin.bundle/Contents/MacOS/game_plugin";
        string dylibPlugin = "/Users/dev/FM27/libgame_plugin.dylib";
        string other = "/usr/lib/libSystem.B.dylib";

        Assert.Equal(0, MacOsMemoryChannel.GetTargetModulePriority(other, "game_plugin"));
        Assert.Equal(1, MacOsMemoryChannel.GetTargetModulePriority(gameAsm, "game_plugin"));
        Assert.True(MacOsMemoryChannel.GetTargetModulePriority(pluginBundle, "game_plugin") > MacOsMemoryChannel.GetTargetModulePriority(gameAsm, "game_plugin"));
        Assert.True(MacOsMemoryChannel.GetTargetModulePriority(dylibPlugin, "game_plugin") > MacOsMemoryChannel.GetTargetModulePriority(gameAsm, "game_plugin"));
    }

    [Fact]
    public void MachOScannerHandlesAdjacentConstBytesArm64HighBitVtableValidationAndWrapperRejection()
    {
        const ulong baseAddr = 0x1_0000_0000UL;
        byte[] img = new byte[0x5000];
        using var mem = new SyntheticMemoryChannel(baseAddr, (uint)img.Length, 0xCAFEBABE, "game_plugin");

        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x00, 4), 0xFEEDFACFu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x04, 4), 0x0100000Cu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x10, 4), 3u);

        int c = 32;
        void WriteSegment64(string segName, ulong vmaddr, ulong vmsize, int initprot, params (string Sect, ulong Addr, ulong Size)[] sects)
        {
            uint cmdSize = (uint)(72 + sects.Length * 80);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c, 4), 0x19u);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 4, 4), cmdSize);
            Encoding.ASCII.GetBytes(segName, img.AsSpan(c + 8, Math.Min(16, segName.Length)));
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(c + 24, 8), vmaddr);
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(c + 32, 8), vmsize);
            BinaryPrimitives.WriteInt32LittleEndian(img.AsSpan(c + 60, 4), initprot);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 64, 4), (uint)sects.Length);
            int sOff = c + 72;
            foreach (var (sName, sAddr, sSize) in sects)
            {
                Encoding.ASCII.GetBytes(sName, img.AsSpan(sOff, Math.Min(16, sName.Length)));
                Encoding.ASCII.GetBytes(segName, img.AsSpan(sOff + 16, Math.Min(16, segName.Length)));
                BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(sOff + 32, 8), sAddr);
                BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(sOff + 40, 8), sSize);
                sOff += 80;
            }
            c += (int)cmdSize;
        }

        WriteSegment64("__TEXT", baseAddr, 0x2000, 0x05,
            ("__text", baseAddr + 0x1000, 0x200),
            ("__cstring", baseAddr + 0x1200, 0x400),
            ("__gcc_except_tab", baseAddr + 0x1600, 0x200));
        WriteSegment64("__DATA_CONST", baseAddr + 0x2000, 0x1000, 0x03,
            ("__const", baseAddr + 0x2000, 0x800));
        WriteSegment64("__DATA", baseAddr + 0x3000, 0x1000, 0x03,
            ("__data", baseAddr + 0x3000, 0x400));
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x14, 4), (uint)(c - 32));

        // 1. Binary non-null constant bytes immediately preceding _ZTS in __const
        img[0x2004] = 0xFF;
        img[0x2005] = 0xFE;
        img[0x2006] = 0xAB;
        img[0x2007] = 0xCD;
        Encoding.ASCII.GetBytes("N2db14DATABASE_TABLEINS_6PERSONEEE\0").CopyTo(img.AsSpan(0x2008));

        // 2. Wrapper specialization inside DATABASE_TABLE<CONTAINER<PERSON>> (must be rejected)
        Encoding.ASCII.GetBytes("N2db14DATABASE_TABLEINS_9CONTAINERINS_6PERSONEEEE\0").CopyTo(img.AsSpan(0x1220));

        // 3. Unwind noise in __gcc_except_tab (must be ignored)
        Encoding.ASCII.GetBytes("St9fake_lsda\0").CopyTo(img.AsSpan(0x1610));
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x1648, 8), baseAddr + 0x1610);

        // 4. type_info entries (with ARM64 high bit 63 set on real table __type_name pointer)
        ulong realTi = baseAddr + 0x2200;
        ulong wrapTi = baseAddr + 0x2220;
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2208, 8), (baseAddr + 0x2008) | 0x8000_0000_0000_0000UL);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2228, 8), baseAddr + 0x1220);

        // 5a. False-positive vtable @ 0x2310 whose slot0 points into __const data instead of __text (rejected)
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2308, 8), realTi);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2310, 8), baseAddr + 0x2700);

        // 5b. Real valid vtable @ 0x2410 whose slot0 points into __text (accepted)
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2408, 8), realTi);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2410, 8), baseAddr + 0x1040);

        // 5c. Wrapper vtable @ 0x2510 whose slot0 points into __text (accepted as vtable, rejected as PERSON table)
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2508, 8), wrapTi);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2510, 8), baseAddr + 0x1080);

        mem.AllocateRegion(baseAddr, img.Length);
        Assert.True(mem.TryWriteBytes(baseAddr, img));

        var sections = Fm27RuntimeScanner.ReadPeSections(mem);
        var descs = Fm27RuntimeScanner.DiscoverRttiTypeDescriptors(mem, sections);
        Assert.Contains(descs, d => d.MangledName == "N2db14DATABASE_TABLEINS_6PERSONEEE");
        Assert.DoesNotContain(descs, d => d.MangledName == "St9fake_lsda");

        ulong fakeInst = 0x2_0000_5000UL;
        ulong wrapInst = 0x2_0000_6000UL;
        ulong realInst = 0x2_0000_7000UL;
        Assert.True(mem.TryWriteBytes(baseAddr + 0x3010, BitConverter.GetBytes(fakeInst)));
        Assert.True(mem.TryWriteBytes(baseAddr + 0x3020, BitConverter.GetBytes(wrapInst)));
        Assert.True(mem.TryWriteBytes(baseAddr + 0x3030, BitConverter.GetBytes(realInst)));

        mem.AllocateRegion(fakeInst, 16);
        mem.TryWriteBytes(fakeInst, BitConverter.GetBytes(baseAddr + 0x2310));
        mem.AllocateRegion(wrapInst, 16);
        mem.TryWriteBytes(wrapInst, BitConverter.GetBytes(baseAddr + 0x2510));
        mem.AllocateRegion(realInst, 16);
        mem.TryWriteBytes(realInst, BitConverter.GetBytes(baseAddr + 0x2410));

        var report = Fm27AutoCalibrator.CalibrateFromChannel(mem);
        var root = JsonNode.Parse(report.GeneratedProfileJson)!.AsObject();
        var build = root["builds"]!.AsArray()[0]!.AsObject();
        Assert.Equal("0x3030", build["personTableRva"]!.GetValue<string>());
    }

    static SyntheticMemoryChannel BuildSyntheticMachO64Module(ulong baseAddr, bool includePersonTable, out ulong vtableRva)
    {
        byte[] img = new byte[0x5000];
        var mem = new SyntheticMemoryChannel(baseAddr, (uint)img.Length, 0xCAFEBABE, "game_plugin");

        // Mach-O 64 header (32 bytes)
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x00, 4), 0xFEEDFACFu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x04, 4), 0x0100000Cu); // CPU_TYPE_ARM64
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x10, 4), 4u);          // ncmds

        int c = 32;
        void WriteSegment64(string segName, ulong vmaddr, ulong vmsize, int initprot, params (string Sect, ulong Addr, ulong Size)[] sects)
        {
            uint cmdSize = (uint)(72 + sects.Length * 80);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 0, 4), 0x19u); // LC_SEGMENT_64
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 4, 4), cmdSize);
            Encoding.ASCII.GetBytes(segName, img.AsSpan(c + 8, Math.Min(16, segName.Length)));
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(c + 24, 8), vmaddr);
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(c + 32, 8), vmsize);
            BinaryPrimitives.WriteInt32LittleEndian(img.AsSpan(c + 60, 4), initprot);
            BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 64, 4), (uint)sects.Length);
            int sOff = c + 72;
            foreach (var (sName, sAddr, sSize) in sects)
            {
                Encoding.ASCII.GetBytes(sName, img.AsSpan(sOff, Math.Min(16, sName.Length)));
                Encoding.ASCII.GetBytes(segName, img.AsSpan(sOff + 16, Math.Min(16, segName.Length)));
                BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(sOff + 32, 8), sAddr);
                BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(sOff + 40, 8), sSize);
                sOff += 80;
            }
            c += (int)cmdSize;
        }

        // __TEXT (R+X): __text @ 0x1000..0x1200, __cstring @ 0x1200..0x1600
        WriteSegment64("__TEXT", baseAddr, 0x2000, 0x05,
            ("__text", baseAddr + 0x1000, 0x200),
            ("__cstring", baseAddr + 0x1200, 0x400));

        // __DATA_CONST: __const @ 0x2000..0x2400
        WriteSegment64("__DATA_CONST", baseAddr + 0x2000, 0x1000, 0x03,
            ("__const", baseAddr + 0x2000, 0x400));

        // __DATA: __data @ 0x3000..0x3400
        WriteSegment64("__DATA", baseAddr + 0x3000, 0x1000, 0x03,
            ("__data", baseAddr + 0x3000, 0x400));

        // LC_UUID (0x1B, size 24)
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 0, 4), 0x1Bu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 4, 4), 24u);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 8, 4), 0x11223344u);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 12, 4), 0x55667788u);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 16, 4), 0x99AABBCBu);
        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(c + 20, 4), 0xDDEEFF00u);
        c += 24;

        BinaryPrimitives.WriteUInt32LittleEndian(img.AsSpan(0x14, 4), (uint)(c - 32));

        // Put primary Itanium mangled name in __cstring
        string primaryName = includePersonTable ? "N2db13ACTUAL_PLAYERE" : "N2SI11GAME_PLAYERE";
        Encoding.ASCII.GetBytes(primaryName + "\0").CopyTo(img.AsSpan(0x1210));
        ulong nameAddr = baseAddr + 0x1210;

        // std::type_info @ 0x2020: [vptr=0, __type_name = nameAddr]
        ulong tiAddr = baseAddr + 0x2020;
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2028, 8), nameAddr);

        // Itanium vtable @ 0x2050 (offset_to_top = -0x10 if includePersonTable else 0, typeinfo = tiAddr, slot0 @ 0x2060)
        vtableRva = 0x2060;
        ulong vtableAddr = baseAddr + vtableRva;
        BinaryPrimitives.WriteInt64LittleEndian(img.AsSpan(0x2050, 8), includePersonTable ? -0x10L : 0L);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2058, 8), tiAddr);
        BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2060, 8), baseAddr + 0x1010);

        ulong personTblVtable = baseAddr + 0x2100;
        if (includePersonTable)
        {
            // Itanium template class N2db14DATABASE_TABLEINS_6PERSONEEE
            Encoding.ASCII.GetBytes("N2db14DATABASE_TABLEINS_6PERSONEEE\0").CopyTo(img.AsSpan(0x1260));
            ulong tblTiAddr = baseAddr + 0x20A0;
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x20A8, 8), baseAddr + 0x1260);
            BinaryPrimitives.WriteInt64LittleEndian(img.AsSpan(0x20F0, 8), 0);
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x20F8, 8), tblTiAddr);
            BinaryPrimitives.WriteUInt64LittleEndian(img.AsSpan(0x2100, 8), baseAddr + 0x1020);
        }

        void WriteRegion(ulong addr, byte[] bytes)
        {
            mem.AllocateRegion(addr, bytes.Length);
            Assert.True(mem.TryWriteBytes(addr, bytes));
        }

        WriteRegion(baseAddr, img);

        // Heap objects & static pointer vector in __data @ 0x3010
        ulong vecMetaAddr = 0x2_0000_1000UL;
        ulong vecBeginAddr = 0x2_0000_2000UL;
        ulong obj0 = 0x2_0000_3000UL;
        ulong obj1 = 0x2_0000_3200UL;
        ulong obj2 = 0x2_0000_3400UL;

        byte[] vecPtrSlot = new byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(vecPtrSlot, vecMetaAddr);
        Assert.True(mem.TryWriteBytes(baseAddr + 0x3010, vecPtrSlot));

        if (includePersonTable)
        {
            ulong tblInstAddr = 0x2_0000_4000UL;
            byte[] tblPtrSlot = new byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(tblPtrSlot, tblInstAddr);
            Assert.True(mem.TryWriteBytes(baseAddr + 0x3020, tblPtrSlot));

            byte[] tblInst = new byte[32];
            BinaryPrimitives.WriteUInt64LittleEndian(tblInst.AsSpan(0, 8), personTblVtable);
            WriteRegion(tblInstAddr, tblInst);
        }

        byte[] vecHeader = new byte[16];
        BinaryPrimitives.WriteUInt64LittleEndian(vecHeader.AsSpan(0, 8), vecBeginAddr);
        BinaryPrimitives.WriteUInt64LittleEndian(vecHeader.AsSpan(8, 8), vecBeginAddr + 24);
        WriteRegion(vecMetaAddr, vecHeader);

        byte[] ptrArray = new byte[24];
        BinaryPrimitives.WriteUInt64LittleEndian(ptrArray.AsSpan(0, 8), obj0);
        BinaryPrimitives.WriteUInt64LittleEndian(ptrArray.AsSpan(8, 8), obj1);
        BinaryPrimitives.WriteUInt64LittleEndian(ptrArray.AsSpan(16, 8), obj2);
        WriteRegion(vecBeginAddr, ptrArray);

        foreach (ulong objAddr in (ulong[])[obj0, obj1, obj2])
        {
            byte[] objBytes = new byte[64];
            BinaryPrimitives.WriteUInt64LittleEndian(objBytes.AsSpan(0, 8), vtableAddr);
            WriteRegion(objAddr, objBytes);
        }

        return mem;
    }
}
