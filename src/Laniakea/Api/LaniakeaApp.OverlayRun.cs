namespace Laniakea;

public sealed partial class LaniakeaApp<TSettings>
{
    private void RunOverlay()
    {
        try
        {
            using var host = new Overlay.LaniakeaOverlay(Setup, _options, _file, _life.Posted);
            Wire(host.Runtime);
            (_runtime, _backend) = (host.Runtime, host);
            host.Run();
            Error = host.Runtime.Error;
        }
        catch (Exception error)
        {
            Error = error;
        }
        finally
        {
            (_runtime, _backend) = (null, null);
            Finish();
        }
    }
}
