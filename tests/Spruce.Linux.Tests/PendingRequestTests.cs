namespace Spruce.Linux.Tests;

public class PendingRequestTests
{
    [Fact]
    public void ZuFrueh_WirdNachgeholt_UndSpaeterDirektAusgefuehrt()
    {
        var request = new PendingRequest();
        var runs = 0;

        request.Raise(); // the second start came before the app was ready
        request.Raise();
        request.Attach(() => runs++);
        Assert.Equal(1, runs);

        request.Raise();
        Assert.Equal(2, runs);
    }

    [Fact]
    public void OhneAnfrage_PassiertBeimAnschliessenNichts()
    {
        var runs = 0;

        new PendingRequest().Attach(() => runs++);

        Assert.Equal(0, runs);
    }
}
