using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;

// 재시도할 때 처음과 같은 내용을 보내는지 확인한다.
public class RpcRequestDtoTests
{
    [Test]
    public void Payload_만든_뒤_원본이_바뀌어도_그대로다()
    {
        var payload = new Dictionary<string, object> { { "slot", 1 } };
        var request = new RpcRequestDto("request", "run", "session", 1, payload);

        payload["slot"] = 2;

        Assert.That(JsonSerializer.Serialize(request.Payload), Is.EqualTo("{\"slot\":1}"));
    }
}
