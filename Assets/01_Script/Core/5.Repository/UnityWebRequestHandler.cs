using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine.Networking;

// WebGL에서는 기본 HttpClient 전송을 쓸 수 없어 UnityWebRequest로 대신 보낸다.
public class UnityWebRequestHandler : HttpMessageHandler
{
    // 기다리기를 멈춘 요청이 계속 남지 않게 끊는다. 가장 긴 제한 시간(15초)보다 길어야 한다.
    private const int AbortSeconds = 20;

    // HttpMessageHandler가 정한 형식이라 여기서만 Task를 반환한다.
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<HttpResponseMessage>();
        SendAsync(request, completion, cancellationToken).Forget();
        return completion.Task;
    }

    private static async UniTaskVoid SendAsync(
        HttpRequestMessage request,
        TaskCompletionSource<HttpResponseMessage> completion,
        CancellationToken cancellationToken)
    {
        try
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            HttpResponseMessage response = await SendWebRequestAsync(request, cancellationToken);
            CompleteInline(() => completion.TrySetResult(response));
        }
        catch (OperationCanceledException)
        {
            CompleteInline(() => completion.TrySetCanceled());
        }
        catch (Exception exception)
        {
            CompleteInline(() => completion.TrySetException(exception));
        }
    }

    private static async UniTask<HttpResponseMessage> SendWebRequestAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        byte[] body = request.Content == null ? null : await request.Content.ReadAsByteArrayAsync();
        using var webRequest = new UnityWebRequest(request.RequestUri, request.Method.Method);
        webRequest.downloadHandler = new DownloadHandlerBuffer();
        webRequest.timeout = AbortSeconds;
        if (body != null)
        {
            webRequest.uploadHandler = new UploadHandlerRaw(body);
        }

        CopyHeaders(request, webRequest);
        UnityWebRequestAsyncOperation operation = webRequest.SendWebRequest();
        // using이 끝나면 요청도 함께 중단되므로 취소는 대기만 멈추면 된다.
        await UniTask.WaitUntil(() => operation.isDone, cancellationToken: cancellationToken);

        // 4xx, 5xx는 서버 응답이므로 라이브러리에 그대로 넘긴다.
        if (webRequest.responseCode == 0)
        {
            throw new HttpRequestException(webRequest.error);
        }

        return CreateResponse(request, webRequest);
    }

    private static void CopyHeaders(HttpRequestMessage request, UnityWebRequest webRequest)
    {
        foreach (var header in request.Headers)
        {
            webRequest.SetRequestHeader(header.Key, string.Join(",", header.Value));
        }

        if (request.Content == null)
        {
            return;
        }

        foreach (var header in request.Content.Headers)
        {
            // 본문 길이는 UnityWebRequest가 직접 정한다.
            if (header.Key != "Content-Length")
            {
                webRequest.SetRequestHeader(header.Key, string.Join(",", header.Value));
            }
        }
    }

    private static HttpResponseMessage CreateResponse(HttpRequestMessage request, UnityWebRequest webRequest)
    {
        var response = new HttpResponseMessage((HttpStatusCode)webRequest.responseCode)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(webRequest.downloadHandler.data ?? Array.Empty<byte>())
        };

        var headers = webRequest.GetResponseHeaders();
        if (headers == null)
        {
            return response;
        }
        foreach (var header in headers)
        {
            if (!response.Headers.TryAddWithoutValidation(header.Key, header.Value))
            {
                response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return response;
    }

    // WebGL에는 스레드 풀이 없다. 동기화 컨텍스트를 비워야 라이브러리의 후속 작업이 이 자리에서 바로 실행된다.
    private static void CompleteInline(Action complete)
    {
        SynchronizationContext previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            complete();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
