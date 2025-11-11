// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Utility
{
    using System;
    using System.Linq;
    using System.Net.WebSockets;
    using System.Text;

    public class WebsocketProxy
    {
        private const bool enableMessageDump = false;

        const string normalClosureMessage = "Closing";
        enum Streams
        {
            stdin = 0x00,
            stdout = 0x01,
            stderr = 0x02,
            resize = 0x03,
            error = 0x04,
            close = 0xff
        }

        private void PrintMessage(string operationName, ArraySegment<byte> data, int length)
        {
            if (!enableMessageDump)
            {
                return;
            }

            if (length > 1)
            {
                var msg = data.Array.Skip(1).ToArray();
                var txt = UTF8Encoding.UTF8.GetString(msg);
                ServiceContext.Instance.TraceEvents.Trace($"{operationName}.Text", $"{(Streams)data[0]}:{txt}");
                ServiceContext.Instance.TraceEvents.Trace($"{operationName}.B64", $"{(Streams)data[0]}:{System.Convert.ToBase64String(data)}");
            }
            else if (length > 0)
            {
                ServiceContext.Instance.TraceEvents.Trace($"{operationName}.Text", $"{(Streams)data[0]}#EOM#");
            }
            else
            {
                ServiceContext.Instance.TraceEvents.Trace($"{operationName}.Text", $"<EMPTY>");
            }
        }

        public async Task<Tuple<WebSocketCloseStatus, string>> RunProxyAsync(WebSocket clientWebsocket, ClientWebSocket serverWebsocket, CancellationToken callCancelled)
        {
            string operationName = $"WebsocketProxy.RunProxyAsync";
            ServiceContext.Instance.TraceEvents.Trace(operationName, $"starting {clientWebsocket.State}, {serverWebsocket.State}");

            string closeDescription = null;
            Task fromClientTask = null;
            Task fromServerTask = null;


            // use to only send close once, ints because interlocked doesn't support bool
            int sourceCloseSent = 0;
            int targetCloseSent = 0;

            WebSocketCloseStatus closeStatus = WebSocketCloseStatus.NormalClosure;
            try
            {
                // One thread will read from the source websocket and forward that to the target
                fromClientTask = Task.Run(async () =>
                {
                    var buffer = new byte[1024 * 4];
                    WebSocketReceiveResult clientStreamReadResult = null;
                    while (true)
                    {
                        try
                        {
                            var receiveFromClientBuffer = new ArraySegment<byte>(buffer, 0, buffer.Length);
                            clientStreamReadResult = await clientWebsocket.ReceiveAsync(
                                receiveFromClientBuffer,
                                CancellationToken.None);
                            ServiceContext.Instance.TraceEvents.Trace($"{operationName}.ReceiveFromClient", $"{Newtonsoft.Json.JsonConvert.SerializeObject(clientStreamReadResult)}");
                            PrintMessage($"{operationName}.ReceiveFromClient", receiveFromClientBuffer, clientStreamReadResult.Count);
                        }
                        catch (WebSocketException ex)
                        {
                            ServiceContext.Instance.TraceEvents.Trace($"{operationName}.ReceiveFromClient.Failed", ex.ToString());

                            closeDescription = normalClosureMessage;
                            closeStatus = WebSocketCloseStatus.NormalClosure;
                            break;
                        }

                        if (clientStreamReadResult.CloseStatus.HasValue
                        || clientWebsocket.State != WebSocketState.Open
                        || serverWebsocket.State != WebSocketState.Open)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName, $"clientStreamReadResult.CloseStatus: '{clientStreamReadResult.CloseStatus}', clientWebsocket.State: '{clientWebsocket.State}', serverWebsocket.State: '{serverWebsocket.State}'");

                            if (clientStreamReadResult.MessageType == WebSocketMessageType.Close)
                            {
                                // atomically check if we have already sent a close to source
                                var original = Interlocked.CompareExchange(ref sourceCloseSent, 1, 0);
                                if (original == 0)
                                {
                                    // source closed graceful and we haven't acked the close yet so do it
                                    await clientWebsocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, normalClosureMessage, CancellationToken.None);
                                    ServiceContext.Instance.TraceEvents.Trace(operationName, "Closing ClientWebsocket");
                                }
                            }

                            break;
                        }

                        var sendToServerBuffer = new ArraySegment<byte>(buffer, 0, clientStreamReadResult.Count);

                        PrintMessage($"{operationName}.SendToServer", sendToServerBuffer, clientStreamReadResult.Count);

                        await serverWebsocket.SendAsync(
                            sendToServerBuffer,
                            clientStreamReadResult.MessageType,
                            clientStreamReadResult.EndOfMessage,
                            CancellationToken.None);
                        if (sendToServerBuffer[0] == 0xFF)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName, "Received CLOSE signal from client");
                            break;
                        }
                    }

                    if (closeDescription == null)
                    {
                        closeDescription = clientStreamReadResult?.CloseStatusDescription ?? normalClosureMessage;
                        closeStatus = clientStreamReadResult?.CloseStatus ?? WebSocketCloseStatus.NormalClosure;
                    }

                    if (serverWebsocket.State == WebSocketState.Open)
                    {
                        // atomically check if we have already sent a close to target
                        var original = Interlocked.CompareExchange(ref targetCloseSent, 1, 0);
                        if (original == 0)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName, "Closing ServerWebsocket");
                            // source is closed and we haven't closed target yet so do it
                            await serverWebsocket.CloseOutputAsync(closeStatus, closeDescription, CancellationToken.None);
                        }
                    }
                });

                // Another thread will read from the target and forward that through to the source websocket
                fromServerTask = Task.Run(async () =>
                {
                    var buffer = new byte[1024 * 4];
                    WebSocketReceiveResult serverStreamReadResult = null;
                    while (true)
                    {
                        try
                        {
                            var receiveFromServerBuffer = new ArraySegment<byte>(buffer, 0, buffer.Length);
                            serverStreamReadResult = await serverWebsocket.ReceiveAsync(
                                receiveFromServerBuffer,
                                CancellationToken.None);
                            // buffer[0] = 1;
                            ServiceContext.Instance.TraceEvents.Trace($"{operationName}.ReceiveFromServer", $"{Newtonsoft.Json.JsonConvert.SerializeObject(serverStreamReadResult)}");
                            PrintMessage($"{operationName}.ReceiveFromServer", receiveFromServerBuffer, serverStreamReadResult.Count);
                        }
                        catch (WebSocketException ex)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName, $"ReceiveFromServer.Failed {ex}");

                            closeDescription = normalClosureMessage;
                            closeStatus = WebSocketCloseStatus.NormalClosure;
                            break;
                        }

                        if (serverStreamReadResult.CloseStatus.HasValue || serverWebsocket.State != WebSocketState.Open || clientWebsocket.State != WebSocketState.Open)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName, $"serverStreamReadResult.CloseStatus: '{serverStreamReadResult.CloseStatus}', serverWebsocket.State: '{serverWebsocket.State}', clientWebsocket.State: '{clientWebsocket.State}'");

                            if (serverStreamReadResult.MessageType == WebSocketMessageType.Close)
                            {
                                // atomically check if we have already sent a close to target
                                var original = Interlocked.CompareExchange(ref targetCloseSent, 1, 0);
                                if (original == 0)
                                {
                                    // target closed graceful and we haven't acked the close yet so do it
                                    await serverWebsocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, normalClosureMessage, CancellationToken.None);
                                    ServiceContext.Instance.TraceEvents.Trace(operationName, "Closing ServerWebsocket");
                                }
                            }

                            break;
                        }

                        var sendToClientBuffer = new ArraySegment<byte>(buffer, 0, serverStreamReadResult.Count);
                        PrintMessage($"{operationName}.SendToClient", sendToClientBuffer, serverStreamReadResult.Count);
                        await clientWebsocket.SendAsync(
                            sendToClientBuffer,
                            serverStreamReadResult.MessageType,
                            serverStreamReadResult.EndOfMessage,
                            CancellationToken.None); 
                        
                        if (sendToClientBuffer[0] == 0xFF)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName, "Received CLOSE signal from server");
                            break;
                        }
                    }

                    if (closeDescription == null)
                    {
                        closeDescription = serverStreamReadResult?.CloseStatusDescription ?? normalClosureMessage;
                        closeStatus = serverStreamReadResult?.CloseStatus ?? WebSocketCloseStatus.NormalClosure;
                    }

                    if (clientWebsocket.State == WebSocketState.Open)
                    {
                        // atomically check if we have already sent a close to source
                        var original = Interlocked.CompareExchange(ref sourceCloseSent, 1, 0);
                        if (original == 0)
                        {
                            // target is closed and we haven't closed source yet so do it
                            await clientWebsocket.CloseOutputAsync(closeStatus, closeDescription, CancellationToken.None);
                            ServiceContext.Instance.TraceEvents.Trace(operationName, "Closing ClientWebsocket");
                        }
                    }
                });

                await Task.WhenAll(fromClientTask, fromServerTask);

                ServiceContext.Instance.TraceEvents.Trace(operationName, "done");
            }
            catch (Exception e)
            {
                ServiceContext.Instance.TraceEvents.Error(operationName, e.ToString());

                closeDescription = $"Error {e.HResult} {e.Message}";
                closeStatus = WebSocketCloseStatus.InternalServerError;

                if (serverWebsocket.State == WebSocketState.Open)
                {
                    await serverWebsocket.CloseOutputAsync(closeStatus, closeDescription, CancellationToken.None);
                }

                if (clientWebsocket.State == WebSocketState.Open)
                {
                    await clientWebsocket.CloseOutputAsync(closeStatus, closeDescription, CancellationToken.None);
                }
            }

            return Tuple.Create(closeStatus, closeDescription);
        }
    }
}
