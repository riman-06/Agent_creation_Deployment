using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var app = builder.Build();

app.MapGet("/", () =>
{
    var html = """
<!DOCTYPE html>
<html>
<head>
    <title>Report Generator</title>
    <style>
        body {
            font-family: Arial, sans-serif;
            max-width: 900px;
            margin: 40px auto;
            padding: 20px;
        }

        input, textarea {
            width: 100%;
            padding: 10px;
            margin-top: 5px;
            margin-bottom: 15px;
        }

        button {
            background: #0078d4;
            color: white;
            border: none;
            padding: 10px 20px;
            cursor: pointer;
        }

        button:hover {
            background: #106ebe;
        }

        #result {
            margin-top: 20px;
            border: 1px solid #ddd;
            padding: 15px;
            white-space: pre-wrap;
            background: #f8f8f8;
        }
    </style>
</head>
<body>

<h1>AI Report Generator</h1>

<label>Statement</label>
<input id="statement" placeholder="Enter statement" />

<label>Supporting Information</label>
<textarea
    id="information"
    rows="10"
    placeholder="Enter supporting information">
</textarea>

<button onclick="generateReport()">
    Generate Report
</button>

<div id="result"></div>

<script>
async function generateReport() {

    const statement =
        document.getElementById("statement").value;

    const information =
        document.getElementById("information").value;

    document.getElementById("result").innerText =
        "Generating report...";

    try {

        const response = await fetch("/report", {
            method: "POST",
            headers: {
                "Content-Type": "application/json"
            },
            body: JSON.stringify({
                statement,
                information
            })
        });

        const data = await response.json();

        if (!response.ok) {
            document.getElementById("result").innerText =
                data.error || "An error occurred.";
            return;
        }

        document.getElementById("result").innerText =
            data.report;
    }
    catch (error) {

        document.getElementById("result").innerText =
            "Failed to generate report.";
    }
}
</script>

</body>
</html>
""";

    return Results.Content(html, "text/html");
});

app.MapPost("/report", async (ReportRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Statement) ||
        string.IsNullOrWhiteSpace(request.Information))
    {
        return Results.BadRequest(new
        {
            error = "Statement and information are required."
        });
    }

    var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");

    if (string.IsNullOrWhiteSpace(token))
    {
        return Results.BadRequest(new
        {
            error = "GITHUB_TOKEN environment variable is missing."
        });
    }

    try
    {
        var report = await GenerateReportAsync(
            request.Statement,
            request.Information,
            token);

        return Results.Ok(new
        {
            report
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

app.Run();

async Task<string> GenerateReportAsync(
    string statement,
    string information,
    string token)
{
    using var httpClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    using var request = new HttpRequestMessage(
        HttpMethod.Post,
        "https://models.inference.ai.azure.com/chat/completions");

    request.Headers.Authorization =
        new AuthenticationHeaderValue("Bearer", token);

    request.Headers.Accept.Add(
        new MediaTypeWithQualityHeaderValue("application/json"));

    var payload = new
    {
        model = "gpt-4o-mini",
        messages = new object[]
        {
            new
            {
                role = "system",
                content =
                    """
                    You are a report writer.

                    Create a concise three-page markdown report.

                    Use exactly three sections separated by:

                    ---

                    Page 1 = Summary
                    Page 2 = Key Details
                    Page 3 = Recommendations

                    Use headings and bullet points.

                    Return only markdown.
                    """
            },
            new
            {
                role = "user",
                content =
                    $"Statement: {statement}\n\nInformation: {information}"
            }
        },
        temperature = 0.2,
        max_tokens = 400
    };

    request.Content =
        new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

    using var response =
        await httpClient.SendAsync(request);

    var body =
        await response.Content.ReadAsStringAsync();

    if (!response.IsSuccessStatusCode)
    {
        throw new InvalidOperationException(
            $"GitHub Models returned {(int)response.StatusCode}: {body}");
    }

    using var document = JsonDocument.Parse(body);

    var content =
        document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

    return string.IsNullOrWhiteSpace(content)
        ? "No report generated."
        : content.Trim();
}

class ReportRequest
{
    public string Statement { get; set; } = "";
    public string Information { get; set; } = "";
}