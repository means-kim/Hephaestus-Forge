using System.Net.Http;
using System.Threading;
using Supabase;

// 게임에서 쓸 Supabase 클라이언트를 만든다.
public static class SupabaseClientFactory
{
    public static Client Create()
    {
        var httpClient = new HttpClient(new UnityWebRequestHandler())
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        var options = new SupabaseOptions
        {
            HttpClient = httpClient,
            AutoRefreshToken = false,
            AutoConnectRealtime = false
        };

        return new Client(SupabaseApi.Url, SupabaseApi.PublishableKey, options);
    }
}
