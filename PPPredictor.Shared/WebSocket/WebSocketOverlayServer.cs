using PPPredictor.Shared.Interfaces;
using System;
using WebSocketSharp.Server;

namespace PPPredictor.WebSocket
{
    internal class WebSocketOverlayServer : IWebSocketOverlayServer
    {
        private WebSocketServer server;

        public void StartSocket()
        {
            try
            {
                server = new WebSocketServer($"ws://localhost:{Plugin.ProfileInfo.StreamOverlayPort}");
                server.AddWebSocketService<PPPreditorWS>("/socket");
                server.Start();
            }
            catch (Exception ex)
            {
                Plugin.ErrorPrint($"Unable to start the stream overlay on port '{Plugin.ProfileInfo.StreamOverlayPort}': {ex.Message}");
                server = null;
            }
        }

        public void CloseSocket()
        {
            server?.Stop();
            // Sending to a stopped server throws, and closing the game during a map still sends the end of the song
            server = null;
        }

        public void SendData(string s)
        {
            if (server != null)
            {
                server.WebSocketServices["/socket"].Sessions.Broadcast(s);
            }
        }
    }

    internal class PPPreditorWS : WebSocketBehavior
    {
        protected override void OnMessage(WebSocketSharp.MessageEventArgs e)
        {
        }
    }
}