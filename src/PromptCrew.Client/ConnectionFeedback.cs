using System.Net;

namespace PromptCrew.Client;

public static class ConnectionFeedback
{
    // Fixed messages deliberately avoid URLs, response bodies, paths, and credentials.
    public static string Describe(Exception error, bool cancelled = false) => error switch
    {
        OperationCanceledException when cancelled => "Operation canceled. Your draft and original request ID are preserved. Check the save status before retrying.",
        OperationCanceledException => "Connection timed out. Check the address or network. Your draft and original request ID are preserved.",
        CrewApiException { Status: 401 } => "Authentication failed. Select a valid API key file.",
        CrewApiException { Status: 403 } => "This key cannot access the project. Choose a key with the required project access.",
        CrewApiException { Status: 409 } => "The record or employee definition changed. Check the save status, refresh, and review the conflict. Your input is preserved.",
        CrewApiException { Status: 404 } => "Project, task, or round not found. Refresh and check the current project.",
        CrewApiException { Status: 502 } => "The address responded with unexpected data. Check the PromptCrew API base URL.",
        CrewApiException { Status: >= 500 } => "The service is temporarily unavailable. Check the save status and retry later.",
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } => "The service address could not be resolved. Check the hostname and network.",
        HttpRequestException => "Cannot connect. Check that the service is running, the address is correct, and the network is available.",
        IOException or UnauthorizedAccessException => "Cannot read the key or save the draft. Check file paths and access permissions.",
        _ => error.Message
    };
}
