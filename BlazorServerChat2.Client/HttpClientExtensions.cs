using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace BlazorServerChat2.Client;

/// <summary>
/// HttpClient の拡張メソッド（WASM用に認証Cookieを含める）
/// </summary>
public static class HttpClientExtensions
{
    /// <summary>
    /// 認証Cookie付きでGETリクエストを送信
    /// </summary>
    /// <param name="client">HTTPクライアント</param>
    /// <param name="requestUri">リクエストURI</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    public static async Task<T?> GetWithCredentialsAsync<T>(
        this HttpClient client,
        string requestUri,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    /// <summary>
    /// 認証Cookie付きでPOSTリクエストを送信し、レスポンスをデシリアライズして返す
    /// </summary>
    /// <param name="client">HTTPクライアント</param>
    /// <param name="requestUri">リクエストURI</param>
    /// <param name="content">リクエスト内容</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    public static async Task<TResponse?> PostWithCredentialsAsync<TResponse>(
        this HttpClient client,
        string requestUri,
        object content,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        request.Content = JsonContent.Create(content);
        
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken);
    }

    /// <summary>
    /// 認証Cookie付きでPUTリクエストを送信し、レスポンスをデシリアライズして返す
    /// </summary>
    /// <param name="client">HTTPクライアント</param>
    /// <param name="requestUri">リクエストURI</param>
    /// <param name="content">リクエスト内容</param>
    /// <param name="cancellationToken">キャンセルトークン</param>
    public static async Task<TResponse?> PutWithCredentialsAsync<TResponse>(
        this HttpClient client,
        string requestUri,
        object content,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, requestUri);
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        request.Content = JsonContent.Create(content);
        
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken);
    }
}
