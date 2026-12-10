using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Client.Core;
using Client.Core.Debug;
using Xunit;

namespace Crystal.Tests;

internal sealed class FakeDebugNode : IDebugNode
{
    public string StableId { get; init; } = "";
    public string TypeName { get; init; } = "Panel";
    public CoreRect Bounds { get; init; }
    public bool Visible { get; init; } = true;
    public bool Enabled { get; init; } = true;
    public bool IsInteractive { get; init; }
    public bool IsFocused { get; set; }
    public string? Text { get; set; }
    public bool TextClipped { get; init; }
    public string? StyleSummary { get; init; }
    public List<IDebugNode> ChildList { get; } = new();
    public IReadOnlyList<IDebugNode> Children => ChildList;

    public int ClickCount { get; private set; }
    public bool InvokeClick() { ClickCount++; return true; }
    public bool SetText(string value) { Text = value; return true; }
    public bool Focus() { IsFocused = true; return true; }
}

internal sealed class FakeDebugHost : IDebugHost
{
    private readonly ConcurrentQueue<Action> _queue = new();
    public FakeDebugNode Root { get; set; } = new() { StableId = "root", TypeName = "Root", Bounds = new CoreRect(0, 0, 1280, 720) };
    public ViewportInfo Viewport { get; set; } = new(1280, 720, 2f, ViewportProfile.Desktop);
    public byte[]? ScreenshotBytes { get; set; } = new byte[] { 0x89, 0x50, 0x4E, 0x47 };
    public int ReloadCount { get; private set; }

    public IDebugNode? GetRootNode() => Root;
    public ViewportInfo GetViewport() => Viewport;
    public void SetViewport(int w, int h, float dpi, ViewportProfile profile) => Viewport = new(w, h, dpi, profile);
    public bool ReloadUi() { ReloadCount++; return true; }
    public byte[]? CaptureScreenshotPng() => ScreenshotBytes;
    public void EnqueueOnMainThread(Action action) => _queue.Enqueue(action);
    public string GetSceneName() => "GameScreen";
    public CorePoint GetPointerPosition() => new(120, 80);
    public string? GetHoveredEntityName() => "Wooma";

    public void PumpAll()
    {
        while (_queue.TryDequeue(out var act))
            act();
    }
}

public sealed class DebugBridgeTests
{
    [Fact]
    public void LayoutLinter_DetectsSmallMobileTargetsOverlapClippingAndOffscreen()
    {
        var root = new FakeDebugNode { StableId = "root", TypeName = "Root", Bounds = new CoreRect(0, 0, 844, 390) };
        root.ChildList.Add(new FakeDebugNode { StableId = "hud/tiny_btn", TypeName = "Button", Bounds = new CoreRect(10, 10, 30, 30), IsInteractive = true });
        root.ChildList.Add(new FakeDebugNode { StableId = "hud/btn_a", TypeName = "Button", Bounds = new CoreRect(100, 100, 60, 60), IsInteractive = true });
        root.ChildList.Add(new FakeDebugNode { StableId = "hud/btn_b", TypeName = "Button", Bounds = new CoreRect(120, 110, 60, 60), IsInteractive = true });
        root.ChildList.Add(new FakeDebugNode { StableId = "hud/clipped", TypeName = "Label", Bounds = new CoreRect(200, 10, 80, 20), Text = "long", TextClipped = true });
        root.ChildList.Add(new FakeDebugNode { StableId = "hud/offscreen", TypeName = "Panel", Bounds = new CoreRect(820, 10, 80, 40) });

        var warnings = DebugLayoutLinter.Lint(root, new ViewportInfo(844, 390, 3f, ViewportProfile.Mobile));

        Assert.Contains(warnings, w => w.Code == "SMALL_TOUCH_TARGET" && w.StableId == "hud/tiny_btn");
        Assert.Contains(warnings, w => w.Code == "SIBLING_OVERLAP");
        Assert.Contains(warnings, w => w.Code == "TEXT_CLIPPED" && w.StableId == "hud/clipped");
        Assert.Contains(warnings, w => w.Code == "OFF_SCREEN" && w.StableId == "hud/offscreen");
    }

    [Fact]
    public async Task DebugBridgeServer_HandlesConcurrentUtf8PostsAndAllCoreEndpoints()
    {
        var host = new FakeDebugHost();
        var input = new FakeDebugNode { StableId = "login/account", TypeName = "TextInput", Bounds = new CoreRect(100, 100, 200, 44), IsInteractive = true };
        var button = new FakeDebugNode { StableId = "login/submit", TypeName = "Button", Bounds = new CoreRect(100, 160, 200, 44), IsInteractive = true };
        host.Root.ChildList.Add(input);
        host.Root.ChildList.Add(button);

        using var session = ClientSessionFactory.Create(new FakeTransport());
        using var server = new DebugBridgeServer(host, session);
        server.Start(0);
        int port = server.BoundPort;
        Assert.True(port > 0);

        using var pumpCts = new CancellationTokenSource();
        var pumpTask = Task.Run(async () =>
        {
            while (!pumpCts.IsCancellationRequested)
            {
                host.PumpAll();
                await Task.Delay(5);
            }
        });

        try
        {
            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

            var treeResp = await http.GetAsync("/tree");
            Assert.Equal(HttpStatusCode.OK, treeResp.StatusCode);
            string treeText = await treeResp.Content.ReadAsStringAsync();
            Assert.Contains("login/account", treeText);
            Assert.Contains("LINT_COUNT=0", treeText);

            // Send 12 concurrent UTF-8 Chinese POST /text calls to verify zero _pendingBody corruption
            var tasks = Enumerable.Range(0, 12).Select(async i =>
            {
                string payload = $"比奇勇士_{i}";
                var resp = await http.PostAsync($"/text?id=login/account", new StringContent(payload, Encoding.UTF8, "text/plain"));
                Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            });
            await Task.WhenAll(tasks);
            Assert.StartsWith("比奇勇士_", input.Text);

            var clickResp = await http.PostAsync("/click?id=login/submit", null);
            Assert.Equal(HttpStatusCode.OK, clickResp.StatusCode);
            Assert.Equal(1, button.ClickCount);

            var vpResp = await http.PostAsync("/viewport?w=844&h=390&dpi=3&profile=mobile", null);
            Assert.Equal(HttpStatusCode.OK, vpResp.StatusCode);
            Assert.Equal(ViewportProfile.Mobile, host.Viewport.Profile);
            Assert.Equal(844, host.Viewport.LogicalWidth);

            var pngResp = await http.GetAsync("/screenshot");
            Assert.Equal(HttpStatusCode.OK, pngResp.StatusCode);
            Assert.Equal("image/png", pngResp.Content.Headers.ContentType?.MediaType);
            Assert.Equal(host.ScreenshotBytes, await pngResp.Content.ReadAsByteArrayAsync());

            var notFound = await http.GetAsync("/does-not-exist");
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        }
        finally
        {
            pumpCts.Cancel();
            await pumpTask;
            server.Stop();
        }
    }
}
