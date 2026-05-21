using OverlayUtility.Core.Interfaces;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace OverlayUtility.Platform.Windows.Audio;

[SupportedOSPlatform("windows")]
public sealed class WindowsAudioOutputService : IAudioOutputService
{
    public bool IsSupported => true;

    public Task ToggleMuteAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        IMMDevice? device = null;
        IAudioEndpointVolume? endpointVolume = null;

        try
        {
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(EDataFlow.ERender, ERole.EMultimedia, out device));

            var interfaceId = typeof(IAudioEndpointVolume).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref interfaceId, ClsCtx.InprocServer, IntPtr.Zero, out var endpointObject));
            endpointVolume = (IAudioEndpointVolume)endpointObject;

            Marshal.ThrowExceptionForHR(endpointVolume.GetMute(out var isMuted));
            var eventContext = Guid.Empty;
            Marshal.ThrowExceptionForHR(endpointVolume.SetMute(!isMuted, ref eventContext));
        }
        finally
        {
            if (endpointVolume is not null)
            {
                Marshal.ReleaseComObject(endpointVolume);
            }

            if (device is not null)
            {
                Marshal.ReleaseComObject(device);
            }

            Marshal.ReleaseComObject(enumerator);
        }

        return Task.CompletedTask;
    }

    private enum EDataFlow
    {
        ERender,
        ECapture,
        EAll,
    }

    private enum ERole
    {
        EConsole,
        EMultimedia,
        ECommunications,
    }

    [Flags]
    private enum ClsCtx : uint
    {
        InprocServer = 0x1,
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int NotImpl1();

        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice endpoint);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, ClsCtx clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object interfacePointer);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr notify);

        int UnregisterControlChangeNotify(IntPtr notify);

        int GetChannelCount(out uint channelCount);

        int SetMasterVolumeLevel(float levelDb, ref Guid eventContext);

        int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);

        int GetMasterVolumeLevel(out float levelDb);

        int GetMasterVolumeLevelScalar(out float level);

        int SetChannelVolumeLevel(uint channelNumber, float levelDb, ref Guid eventContext);

        int SetChannelVolumeLevelScalar(uint channelNumber, float level, ref Guid eventContext);

        int GetChannelVolumeLevel(uint channelNumber, out float levelDb);

        int GetChannelVolumeLevelScalar(uint channelNumber, out float level);

        int SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, ref Guid eventContext);

        int GetMute(out bool isMuted);
    }
}
