using NUnit.Framework;

public class WebGlRequestTests
{
    [TestCase("ending")]
    [TestCase("credits")]
    [TestCase("result")]
    [TestCase("confirmed")]
    public void EndingRequestKeepsRunAndPhaseInsidePayload(string phase)
    {
        var request = new RpcRequestDto("request", null, "session", null,
            new EndingPhaseRequestDto("run", phase));

        Assert.IsNull(request.RunId);
        Assert.IsNull(request.ExpectedVersion);
        Assert.AreEqual("run", request.Payload.GetProperty("run_id").GetString());
        Assert.AreEqual(phase, request.Payload.GetProperty("phase").GetString());
        Assert.AreEqual(2, System.Linq.Enumerable.Count(request.Payload.EnumerateObject()));
    }
}
