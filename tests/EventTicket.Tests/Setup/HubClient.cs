using System.Collections.Concurrent;
using System.Net;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;

namespace EventTicket.Tests.Setup;

/// <summary>An open page that is connected to a hub.</summary>
public sealed class HubClient : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, object> _messages = new();
    private readonly HubConnection _connection;

    public HubClient(TestApp app, string url, CookieContainer cookies) =>
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(app.Server.BaseAddress, url), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory =
                    _ => new CookieContainerHandler(cookies) { InnerHandler = app.Server.CreateHandler() };
            })
            .Build();

    /// <summary>Keeps the messages with this name for <see cref="NextAsync{T}"/>. Call it before starting.</summary>
    public HubClient Listen<T>(string message)
    {
        var received = Channel.CreateUnbounded<T>();
        _messages[message] = received;
        _connection.On<T>(message, value => received.Writer.TryWrite(value));
        return this;
    }

    public Task StartAsync() => _connection.StartAsync();

    public Task<T> InvokeAsync<T>(string method, params object?[] args) => _connection.InvokeCoreAsync<T>(method, args);

    /// <summary>
    /// Waits for the next message. The server sends messages in order, so when this is the expected one,
    /// no other message was sent before it.
    /// </summary>
    public async Task<T> NextAsync<T>(string message)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        return await ((Channel<T>)_messages[message]).Reader.ReadAsync(timeout.Token);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
