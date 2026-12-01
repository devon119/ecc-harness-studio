using System.Net;
using System.Text;
using ECCSELECTION.Web.Models.Enums;
using ECCSELECTION.Web.Options;
using ECCSELECTION.Web.Services;
using ECCSELECTION.Web.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ECCSELECTION.Tests.Services;

public class GeminiCurationServiceTests
{
    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_handler(request));
    }

    private sealed class StubOptionsMonitor<T>(T currentValue) : IOptionsMonitor<T>
    {
        public T CurrentValue { get; } = currentValue;
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    [Fact]
    public async Task CurateAsync_WithNativeGeminiApi_FiltersSuitesMovesUnselectedToCandidatesAndSetsPlaybook()
    {
        var geminiResponse = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      {
                        "text": "{\"selectedIds\":[1,2],\"reasons\":{\"1\":\"核心審查專家\",\"2\":\"必備測試流程\"},\"playbookMarkdown\":\"# Custom Playbook\\nStep 1\"}"
                      }
                    ]
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(geminiResponse, Encoding.UTF8, "application/json")
        });

        var service = new GeminiCurationService(
            new HttpClient(handler),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = "AIza-test",
                Model = "gemini-2.5-flash"
            }),
            NullLogger<GeminiCurationService>.Instance);

        var baseline = BuildSampleResult();
        var curated = await service.CurateAsync(baseline);

        Assert.Equal("Gemini API", curated.CurationSource);
        Assert.Contains("# Custom Playbook", curated.HarnessPlaybookMarkdown);
        var suite = Assert.Single(curated.Suites);
        Assert.Single(suite.PairedSkills);
        Assert.Equal(2, suite.PairedSkills[0].ComponentId);
        Assert.Contains(curated.AdditionalCandidates, c => c.ComponentId == 3);
    }

    [Fact]
    public void TryApplyExternalCurationJson_WithValidChromePaste_AppliesSelectionAndPlaybook()
    {
        var service = new GeminiCurationService(
            new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions()),
            NullLogger<GeminiCurationService>.Instance);

        var baseline = BuildSampleResult();
        var pasted = """
            ```json
            {
              "selectedIds": [1, 3],
              "reasons": { "3": "資安底線必選" },
              "playbookMarkdown": "# Chrome Gemini Playbook"
            }
            ```
            """;

        var ok = service.TryApplyExternalCurationJson(baseline, pasted, out var err);

        Assert.True(ok);
        Assert.Null(err);
        Assert.Equal("Chrome Gemini Web", baseline.CurationSource);
        Assert.Equal("# Chrome Gemini Playbook", baseline.HarnessPlaybookMarkdown);
        Assert.Empty(baseline.Suites[0].PairedSkills);
        Assert.Single(baseline.Suites[0].PairedRules);
        Assert.Contains(baseline.AdditionalCandidates, c => c.ComponentId == 2);
    }

    [Fact]
    public void BuildDeterministicPlaybook_IncludesAllFiveGuardrailCheckboxes()
    {
        var sample = BuildSampleResult();
        var playbook = GeminiCurationService.BuildDeterministicPlaybook(sample);

        Assert.Contains("規格先行卡點", playbook);
        Assert.Contains("品質閘門腳本", playbook);
        Assert.Contains("證據輸出契約", playbook);
        Assert.Contains("Git Pre-Commit 卡點", playbook);
        Assert.Contains("IDE 自動載入規則 & Hooks", playbook);
    }

    [Fact]
    public void GetRuntimeStatus_CoversAllThreeModesAndNeverExposesApiKeyInEndpointHost()
    {
        const string geminiKey = "AIza-super-secret-key";
        const string openAiKey = "sk-super-secret-key";

        var nativeService = new GeminiCurationService(
            new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = geminiKey,
                Endpoint = "https://generativelanguage.googleapis.com/v1beta?key=" + geminiKey,
                Model = "gemini-2.5-flash"
            }),
            NullLogger<GeminiCurationService>.Instance);

        var nativeStatus = nativeService.GetRuntimeStatus();
        Assert.True(nativeStatus.IsConfigured);
        Assert.Equal("GeminiNative", nativeStatus.Mode);
        Assert.Equal("generativelanguage.googleapis.com/v1beta", nativeStatus.EndpointHost);
        Assert.DoesNotContain(geminiKey, nativeStatus.EndpointHost, StringComparison.Ordinal);

        var openAiService = new GeminiCurationService(
            new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = openAiKey,
                Endpoint = "https://api.openai.com/v1/chat/completions?token=secret",
                Model = "gpt-4o-mini"
            }),
            NullLogger<GeminiCurationService>.Instance);

        var openAiStatus = openAiService.GetRuntimeStatus();
        Assert.True(openAiStatus.IsConfigured);
        Assert.Equal("OpenAiCompatible", openAiStatus.Mode);
        Assert.Equal("api.openai.com/v1/chat/completions", openAiStatus.EndpointHost);
        Assert.DoesNotContain(openAiKey, openAiStatus.EndpointHost, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", openAiStatus.EndpointHost, StringComparison.Ordinal);

        var fallbackService = new GeminiCurationService(
            new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = string.Empty,
                Model = "gemini-2.5-flash"
            }),
            NullLogger<GeminiCurationService>.Instance);

        var fallbackStatus = fallbackService.GetRuntimeStatus();
        Assert.False(fallbackStatus.IsConfigured);
        Assert.Equal("DeterministicFallback", fallbackStatus.Mode);
        Assert.Equal(string.Empty, fallbackStatus.EndpointHost);
    }

    [Fact]
    public async Task TestConnectionAsync_WhenKeyNotConfigured_DoesNotSendHttpAndReturnsFalse()
    {
        var httpCalled = false;
        var handler = new StubHttpMessageHandler(_ =>
        {
            httpCalled = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var service = new GeminiCurationService(
            new HttpClient(handler),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = ""
            }),
            NullLogger<GeminiCurationService>.Instance);

        var result = await service.TestConnectionAsync();

        Assert.False(httpCalled);
        Assert.False(result.Success);
        Assert.Equal("DeterministicFallback", result.Mode);
    }

    [Fact]
    public async Task TestConnectionAsync_WhenKeyConfiguredAndHttp200_ReturnsSuccessTrue()
    {
        var geminiResponse = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "text": "OK" }
                    ]
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(geminiResponse, Encoding.UTF8, "application/json")
        });

        var service = new GeminiCurationService(
            new HttpClient(handler),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = "AIza-valid-test",
                Model = "gemini-2.5-flash"
            }),
            NullLogger<GeminiCurationService>.Instance);

        var result = await service.TestConnectionAsync();

        Assert.True(result.Success);
        Assert.Equal("GeminiNative", result.Mode);
        Assert.Equal("gemini-2.5-flash", result.Model);
    }

    [Fact]
    public async Task TestConnectionAsync_WhenHttpFails_SafelyDegradesAndReturnsSuccessFalse()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("{\"error\":\"invalid key\"}", Encoding.UTF8, "application/json")
        });

        var service = new GeminiCurationService(
            new HttpClient(handler),
            new StubOptionsMonitor<LlmEnrichmentOptions>(new LlmEnrichmentOptions
            {
                Enabled = true,
                ApiKey = "AIza-invalid-test",
                Model = "gemini-2.5-flash"
            }),
            NullLogger<GeminiCurationService>.Instance);

        var result = await service.TestConnectionAsync();

        Assert.False(result.Success);
        Assert.Equal("GeminiNative", result.Mode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorDetail));
    }

    private static WizardResultViewModel BuildSampleResult() => new()
    {
        Request = new WizardRequestViewModel
        {
            ProjectType = "API",
            ProjectLifecycle = "Greenfield",
            ArchStyle = "Clean",
            TechStacks = ["dotnet"],
            SdlcRoles = ["QA"]
        },
        Suites =
        [
            new HarnessSuiteViewModel
            {
                SuiteId = "suite-1",
                LeadAgent = new RecommendedComponentItem { ComponentId = 1, ComponentType = ComponentType.Agent, Name = "kotlin-reviewer", Score = 90 },
                CoveredRoles = ["QA (品保審查)"],
                PairedSkills = [new RecommendedComponentItem { ComponentId = 2, ComponentType = ComponentType.Skill, Name = "kotlin-testing", Score = 80 }],
                PairedRules = [new RecommendedComponentItem { ComponentId = 3, ComponentType = ComponentType.Rule, Name = "security", Score = 70 }]
            }
        ]
    };
}
