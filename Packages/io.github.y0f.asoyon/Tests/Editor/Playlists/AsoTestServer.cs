using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Asoyon.Tests
{
    // A web server on this computer, so that no test needs the network.
    public sealed class AsoTestServer : IDisposable
    {
        public sealed class Page
        {
            public int Status = 200;
            public string Type = "text/html; charset=utf-8";
            public byte[] Body = new byte[0];
            public int HeadStatus;
            public int Delay;
        }

        public readonly string Address;
        // "GET /path?query", in the order of arrival.
        public readonly List<string> Asked = new List<string>();
        public readonly List<string> Bodies = new List<string>();

        private readonly HttpListener listener = new HttpListener();
        private readonly Dictionary<string, Page> pages = new Dictionary<string, Page>();

        public AsoTestServer()
        {
            TcpListener free = new TcpListener(IPAddress.Loopback, 0);
            free.Start();
            int port = ((IPEndPoint)free.LocalEndpoint).Port;
            free.Stop();
            Address = "http://127.0.0.1:" + port;
            listener.Prefixes.Add(Address + "/");
            listener.Start();
            listener.BeginGetContext(Answer, null);
        }

        public Page Add(string path, string body = "", int status = 200, string type = "text/html; charset=utf-8")
        {
            Page page = new Page { Status = status, Type = type, Body = Encoding.UTF8.GetBytes(body) };
            lock (pages) pages[path] = page;
            return page;
        }

        private void Answer(IAsyncResult result)
        {
            HttpListenerContext context;
            try
            {
                context = listener.EndGetContext(result);
                listener.BeginGetContext(Answer, null);
            }
            catch (Exception e) when (e is ObjectDisposedException || e is HttpListenerException || e is InvalidOperationException)
            {
                return;
            }
            string path = context.Request.Url.AbsolutePath;
            string body = new StreamReader(context.Request.InputStream, Encoding.UTF8).ReadToEnd();
            Page page;
            lock (pages)
            {
                Asked.Add(context.Request.HttpMethod + " " + context.Request.Url.PathAndQuery);
                Bodies.Add(body);
                if (!pages.TryGetValue(path, out page)) page = new Page { Status = 404 };
            }
            if (page.Delay > 0) Thread.Sleep(page.Delay);
            try
            {
                bool head = context.Request.HttpMethod == "HEAD";
                context.Response.StatusCode = head && page.HeadStatus > 0 ? page.HeadStatus : page.Status;
                context.Response.ContentType = page.Type;
                if (!head)
                {
                    context.Response.ContentLength64 = page.Body.Length;
                    context.Response.OutputStream.Write(page.Body, 0, page.Body.Length);
                }
                context.Response.Close();
            }
            catch (Exception e) when (e is IOException || e is HttpListenerException || e is ObjectDisposedException || e is SocketException)
            {
            }
        }

        public void Dispose()
        {
            listener.Close();
        }
    }
}
