using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using PlantLogger.Domain.Entities;
using PlantLogger.Domain.Enums;
using PlantLogger.Domain.Services;
using PlantLogger.Infrastructure.Modbus;

namespace PlantLogger.Tests.Integration;

public sealed class ModbusConnectionRecoveryTests
{
    [Fact]
    public async Task FailedRead_InvalidatesTransport()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await using var client = new NModbusClient(NullLogger<NModbusClient>.Instance);
        client.SetRequestTimeout(250);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var accept = listener.AcceptTcpClientAsync(deadline.Token);
        await client.ConnectAsync("127.0.0.1", port, 2000, deadline.Token);
        using var peer = await accept;
        Assert.True(client.IsConnected);

        // Close the peer before it can answer a Modbus request.
        peer.Close();
        await Assert.ThrowsAnyAsync<Exception>(
            () => client.ReadHoldingRegistersAsync(1, 0, 1, deadline.Token));

        Assert.False(client.IsConnected);
        Assert.Equal(ConnectionState.Faulted, client.State);

        var reconnect = listener.AcceptTcpClientAsync(deadline.Token);
        await client.ConnectAsync("127.0.0.1", port, 2000, deadline.Token);
        using var secondPeer = await reconnect;
        Assert.True(client.IsConnected);
    }

    [Fact]
    public async Task CancelledCollection_PropagatesCancellation()
    {
        await using var service = new ModbusConnectionService(
            NullLogger<ModbusConnectionService>.Instance,
            NullLoggerFactory.Instance,
            new RegisterDecoder(),
            new RegisterAddressConverter());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ReadEnabledMappingsAsync(
                new PlcConfiguration { IsSimulationMode = true },
                Array.Empty<PlcRegisterMapping>(), cts.Token));

        Assert.Equal(ConnectionState.Disconnected, service.State);
    }
}
