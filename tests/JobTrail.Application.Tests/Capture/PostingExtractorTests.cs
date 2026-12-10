using System.Text.Json;
using JobTrail.Application.Ai;
using JobTrail.Application.Capture;
using JobTrail.Application.Common;
using JobTrail.Domain.Common;

namespace JobTrail.Application.Tests.Capture;

public class PostingExtractorTests
{
    private static readonly Guid LogId = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Valid_answer_becomes_a_cleaned_suggestion()
    {
        var ai = new FakeAiClient("""
            {"isJobPosting":true,"company":" Example Software GmbH ","title":"Software Developer","location":"Example City",
             "remote":"hybrid","salary":"60–70k","description":"Build things.","source":"Company website",
             "contact":{"name":"Erika Example","role":"Team lead","email":"erika@example.com","phone":" "}}
            """);

        var suggestion = await new PostingExtractor(ai).ExtractAsync(
            new PostingSource("Posting text", " https://jobs.example.com/123 ", "Software Developer – Example"), Ct);

        Assert.Equal(new PostingSuggestion(
            "Example Software GmbH", "Software Developer", "Example City", "hybrid", "60–70k", "Build things.",
            new ContactSuggestion("Erika Example", "Team lead", "erika@example.com", null),
            "Company website", "https://jobs.example.com/123", false, LogId), suggestion);
        var request = Assert.Single(ai.Requests);
        Assert.Equal("capture", request.Purpose);
        Assert.Equal("URL: https://jobs.example.com/123\nPage title: Software Developer – Example\n\nPosting text", request.Input);
        Assert.Equal(PostingExtractionPrompt.Instructions, request.Instructions);
    }

    [Fact]
    public async Task Contact_without_name_is_dropped()
    {
        var ai = new FakeAiClient(Answer(contact: """{"name":"","role":"HR","email":null,"phone":null}"""));

        var suggestion = await new PostingExtractor(ai).ExtractAsync(new PostingSource("text"), Ct);

        Assert.Null(suggestion.Contact);
    }

    [Theory]
    [InlineData("""{"isJobPosting":false,"company":null,"title":null,"location":null,"remote":null,"salary":null,"description":null,"contact":null,"source":null}""")]
    [InlineData("""{"isJobPosting":true,"company":"Example GmbH","title":" ","location":null,"remote":null,"salary":null,"description":null,"contact":null,"source":null}""")]
    [InlineData("""{"isJobPosting":true,"company":null,"title":"Developer","location":null,"remote":null,"salary":null,"description":null,"contact":null,"source":null}""")]
    public async Task Missing_title_or_company_is_not_a_posting(string answer)
    {
        var error = await Assert.ThrowsAsync<UnprocessableException>(
            () => new PostingExtractor(new FakeAiClient(answer)).ExtractAsync(new PostingSource("text"), Ct));

        Assert.Equal(CaptureErrorCodes.NotAPosting, error.Code);
    }

    [Theory]
    [InlineData("""{"company":"Example GmbH","title":"Developer"}""")]
    [InlineData("""{"isJobPosting":"yes"}""")]
    [InlineData("""[1,2]""")]
    public async Task Answer_with_wrong_structure_is_an_invalid_response(string answer)
    {
        var error = await Assert.ThrowsAsync<AiException>(
            () => new PostingExtractor(new FakeAiClient(answer)).ExtractAsync(new PostingSource("text"), Ct));

        Assert.Equal(AiErrorCodes.InvalidResponse, error.Code);
    }

    [Fact]
    public async Task Provider_errors_pass_through()
    {
        var ai = new FakeAiClient(error: new AiException(AiErrorCodes.RateLimited, "Slow down."));

        var error = await Assert.ThrowsAsync<AiException>(() => new PostingExtractor(ai).ExtractAsync(new PostingSource("text"), Ct));

        Assert.Equal(AiErrorCodes.RateLimited, error.Code);
    }

    [Theory]
    [InlineData("", null, DomainErrorCodes.Required)]
    [InlineData("text", "ftp://example.com/job", DomainErrorCodes.InvalidUrl)]
    [InlineData("text", "not a url", DomainErrorCodes.InvalidUrl)]
    public async Task Invalid_input_is_rejected_before_calling_ai(string text, string? url, string code)
    {
        var ai = new FakeAiClient(Answer());

        var error = await Assert.ThrowsAsync<DomainException>(() => new PostingExtractor(ai).ExtractAsync(new PostingSource(text, url), Ct));

        Assert.Equal(code, error.Code);
        Assert.Empty(ai.Requests);
    }

    [Fact]
    public async Task Long_text_is_cut_with_a_note()
    {
        var ai = new FakeAiClient(Answer());
        var text = new string('x', PostingExtractionPrompt.MaxInputCharacters + 100);

        var suggestion = await new PostingExtractor(ai).ExtractAsync(new PostingSource(text), Ct);

        Assert.True(suggestion.InputTruncated);
        var input = Assert.Single(ai.Requests).Input;
        Assert.EndsWith(PostingExtractionPrompt.TruncationNote, input, StringComparison.Ordinal);
        Assert.Equal(PostingExtractionPrompt.MaxInputCharacters + 1 + PostingExtractionPrompt.TruncationNote.Length, input.Length);
    }

    [Fact]
    public void Schema_requires_every_property_and_allows_no_others()
    {
        var schema = PostingExtractionPrompt.Schema;
        var properties = schema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order();
        var required = schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()).Order();

        Assert.Equal(properties, required);
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
    }

    private static string Answer(string contact = "null") => $$"""
        {"isJobPosting":true,"company":"Example GmbH","title":"Developer","location":null,"remote":null,
         "salary":null,"description":null,"contact":{{contact}},"source":null}
        """;

    private sealed class FakeAiClient(string? answer = null, AiException? error = null) : IAiClient
    {
        public List<AiRequest> Requests { get; } = [];

        public AiStatus GetStatus() => new(true, "Fake", "fake-model");

        public Task<AiResult> GenerateJsonAsync(AiRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (error is not null)
            {
                throw error;
            }

            return Task.FromResult(new AiResult(JsonDocument.Parse(answer!).RootElement.Clone(), LogId));
        }
    }
}
