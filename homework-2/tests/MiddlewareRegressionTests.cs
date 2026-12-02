using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Shouldly;
using SupportTickets.Api.Middleware;
using SupportTickets.Tests.TestHelpers;

namespace SupportTickets.Tests;

public class MiddlewareRegressionTests
{
    [Theory]
    [InlineData("unexpected", 500, "An unexpected internal error occurred.")]
    [InlineData("cancelled", 499, "")]
    [InlineData("bad", 413, "Too large")]
    [InlineData("format", 400, "Malformed document")]
    public async Task Middleware_SanitizesUnexpectedErrorsAndHandlesCancellation(string kind, int status, string expected)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        using var cancellation = new CancellationTokenSource();
        if (kind == "cancelled") { cancellation.Cancel(); context.RequestAborted = cancellation.Token; }
        var middleware = new ExceptionHandlingMiddleware(_ => throw kind switch
        {
            "cancelled" => new OperationCanceledException(),
            "bad" => new BadHttpRequestException("Too large", 413),
            "format" => new FormatException("Malformed document"),
            _ => new InvalidOperationException("SECRET connection password")
        }, new FakeLogger<ExceptionHandlingMiddleware>());
        await middleware.InvokeAsync(context);
        context.Response.StatusCode.ShouldBe(status);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        body.ShouldNotContain("SECRET");
        if (expected.Length > 0) { body.ShouldContain(expected); body.ShouldContain("trace_id"); }
        else body.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("category")]
    [InlineData("priority")]
    [InlineData("status")]
    public async Task InvalidFilterEnums_ReturnFieldErrors(string field)
    {
        using var factory = new CustomWebApplicationFactory(); using var client = factory.CreateClient();
        var response = await client.GetAsync($"/tickets?{field}=invalid");
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain(field);
    }

    [Fact]
    public async Task InvalidUpdateFields_ReturnErrorsWithoutChangingStoredTicket()
    {
        using var factory = new CustomWebApplicationFactory(); using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/tickets", new { customer_id = "C", customer_email = "c@example.com", customer_name = "User", subject = "Original", description = "Description long enough." });
        var ticket = (await created.Content.ReadFromJsonAsync<SupportTickets.Api.Models.Ticket>(CustomWebApplicationFactory.ApiJsonOptions))!;
        var response = await client.PutAsJsonAsync($"/tickets/{ticket.Id}", new { customer_id = " ", customer_email = "bad", customer_name = " ", subject = " ", description = "short", category = "bad", priority = "bad", status = "bad", metadata = new { source = "bad", device_type = "bad" } });
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadAsStringAsync();
        foreach (var field in new[] { "customer_id", "customer_email", "customer_name", "subject", "description", "category", "priority", "status", "metadata.source", "metadata.device_type" }) error.ShouldContain(field);
        var saved = (await client.GetFromJsonAsync<SupportTickets.Api.Models.Ticket>($"/tickets/{ticket.Id}", CustomWebApplicationFactory.ApiJsonOptions))!;
        saved.Subject.ShouldBe("Original"); saved.CustomerEmail.ShouldBe("c@example.com");
    }
}
