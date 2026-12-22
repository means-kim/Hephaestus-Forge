using System.Net.Http;
using System.Threading;
using Supabase;

// 게임에서 쓸 Supabase 클라이언트를 만든다.
public static class SupabaseClientFactory
{
    private const string Url = "https://wzvddtmxpwdehajhpjtj.supabase.co";

    // 공개해도 되는 anon key다. 데이터 보호는 RLS와 RPC 권한이 맡는다.
    private const string AnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6Ind6dmRkdG14cHdkZWhhamhwanRqIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTc4NzQ3OTIsImV4cCI6MjExMzQ1MDc5Mn0.zhYo4A-BhhH7vK0v71FcrSfkVG8NUryB7x_xdIJJDrU";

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

        return new Client(Url, AnonKey, options);
    }
}
