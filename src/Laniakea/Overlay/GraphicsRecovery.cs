using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SharpGen.Runtime;

namespace Laniakea.Overlay;

// Recovery budget shared by the initial failure and subsequent rebuilds.
internal sealed class GraphicsRecovery(int limit)
{
    private int _attempts;

    internal void Presented() => _attempts = 0;

    internal bool TryRebuild(Exception failure, Action prepare, Action rebuild, out Exception? retry)
    {
        if (failure is OutOfMemoryException || _attempts >= limit)
            ExceptionDispatchInfo.Throw(failure);
        _attempts++;
        retry = null;
        prepare(); // teardown and cache errors are not failed graphics constructions
        try
        {
            rebuild();
            return true;
        }
        catch (Exception error) when (_attempts < limit && IsReplacementLoss(error))
        {
            retry = error;
            return false;
        }
    }

    private static bool IsReplacementLoss(Exception error)
    {
        var code = error switch
        {
            SharpGenException dxgi => dxgi.ResultCode.Code,
            COMException com => com.HResult,
            _ => 0,
        };
        // DXGI_ERROR_DEVICE_REMOVED or DXGI_ERROR_DEVICE_RESET. Invalid calls,
        // device hung and other construction errors still fail immediately.
        return (uint)code is 0x887A0005 or 0x887A0007;
    }
}
