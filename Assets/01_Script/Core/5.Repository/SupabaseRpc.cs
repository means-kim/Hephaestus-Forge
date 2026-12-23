using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using Supabase;
using Supabase.Postgrest.Exceptions;

// RPC를 호출하고, 확정 응답을 받지 못하면 RequestFailedException으로 바꿔 던진다.
public static class SupabaseRpc
{
    public static UniTask<T> CallAsync<T>(Client client, string rpcName, Dictionary<string, object> parameters)
    {
        return CallAsync(client, rpcName, parameters, json => JsonSerializer.Deserialize<T>(json));
    }

    public static async UniTask<T> CallAsync<T>(
        Client client, string rpcName, Dictionary<string, object> parameters, Func<string, T> read)
    {
        try
        {
            var response = await client.Rpc(rpcName, parameters);
            return read(response.Content);
        }
        catch (PostgrestException exception)
        {
            throw new RequestFailedException(ToFailure(exception.StatusCode), exception);
        }
        catch (HttpRequestException exception)
        {
            throw new RequestFailedException(RequestFailure.Transient, exception);
        }
        catch (JsonException exception)
        {
            throw new RequestFailedException(RequestFailure.Unexpected, exception);
        }
    }

    public static RequestFailure ToFailure(int statusCode)
    {
        return statusCode switch
        {
            401 => RequestFailure.Unauthorized,
            408 => RequestFailure.Transient,
            429 => RequestFailure.Transient,
            >= 500 => RequestFailure.Transient,
            _ => RequestFailure.Unexpected
        };
    }
}
