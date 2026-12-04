using HunterPie.Core.Address.Map;
using HunterPie.Core.Client;
using HunterPie.Core.Extensions;
using HunterPie.Core.Game;
using HunterPie.Core.Native.IPC;
using HunterPie.Core.Native.IPC.Handlers.Internal.Initialize;
using HunterPie.Core.Native.IPC.Handlers.Internal.Initialize.Models;
using HunterPie.Integrations.Datasources.MonsterHunterRise;
using HunterPie.Integrations.Datasources.MonsterHunterWorld;
using HunterPie.Platforms.Windows.Api.Kernel;
using System.Diagnostics;
using System.IO;

namespace HunterPie.DPS.Services;

/// <summary>
/// Handles HunterPie.Native.dll IPC initialization for MHW and MHRise.
/// MHWilds reads memory directly and requires no DLL injection.
/// </summary>
internal static class NativeSupportHelper
{
    private const string NativeDllName = "HunterPie.Native.dll";

    public static async Task InitializeIfNeededAsync(IContext context)
    {
        if (context is MHRContext)
        {
            await PatchRiseIntegrityAsync(context);
            await InjectAndConnectAsync(
                context,
                IPCInitializationHostType.MHRise,
                [AddressMap.GetAbsolute("FUN_CALCULATE_ENTITY_DAMAGE")]
            );
        }
        else if (context is MHWContext)
        {
            await InjectAndConnectAsync(
                context,
                IPCInitializationHostType.MHWorld,
                [AddressMap.GetAbsolute("FUN_DEAL_DAMAGE")]
            );
        }
    }

    private static async Task InjectAndConnectAsync(
        IContext context,
        IPCInitializationHostType hostType,
        nint[] addresses)
    {
        string nativePath = ClientInfo.GetPathFor(Path.Combine("libs", NativeDllName));
        if (!File.Exists(nativePath))
            return;

        bool alreadyInjected = context.Process.SystemProcess.Modules
            .Cast<ProcessModule>()
            .Any(m => string.Equals(m.ModuleName, NativeDllName, StringComparison.OrdinalIgnoreCase));

        if (!alreadyInjected)
            await context.Process.Memory.InjectAsync(nativePath);

        for (int i = 0; i <= 10; i++)
        {
            if (await IPCService.Initialize())
                break;

            await Task.Delay(i * 100);
        }

        await IPCInitializationMessageHandler.RequestIPCInitializationAsync(hostType, addresses);
    }

    private static async Task PatchRiseIntegrityAsync(IContext context)
    {
        nint[] crcFuncs =
        [
            AddressMap.GetAbsolute("CRC_FUNC_1"),
            AddressMap.GetAbsolute("CRC_FUNC_2"),
            AddressMap.GetAbsolute("CRC_FUNC_3")
        ];
        byte[][] originals =
        [
            AddressMap.Get<int[]>("CRC_ORIGINAL_FUNC_1").Select(e => (byte)e).ToArray(),
            AddressMap.Get<int[]>("CRC_ORIGINAL_FUNC_2").Select(e => (byte)e).ToArray(),
            AddressMap.Get<int[]>("CRC_ORIGINAL_FUNC_3").Select(e => (byte)e).ToArray()
        ];
        byte[] patch = [0xB0, 0x00, 0xC3];

        for (int i = 0; i < crcFuncs.Length; i++)
        {
            nint addr = crcFuncs[i];
            if (addr.IsNullPointer())
                continue;

            byte[] current = await context.Process.Memory.ReadAsync<byte>(addr, 3);
            if (originals[i].SequenceEqual(current))
                await context.Process.Memory.InjectAsmAsync(addr, patch);
        }

        nint ntdll = await Task.Run(() => Kernel32.GetModuleHandle("ntdll"));
        if (ntdll.IsNullPointer())
            return;

        nint ntProtect = await Task.Run(() => Kernel32.GetProcAddress(ntdll, "NtProtectVirtualMemory"));
        if (!ntProtect.IsNullPointer())
            await context.Process.Memory.InjectAsmAsync(ntProtect, [0x4C, 0x8B, 0xD1, 0xB8, 0x50, 0x00, 0x00, 0x00]);
    }
}
