using System.Text.Json;

namespace JobTrail.Application.Mail;

/// <summary>Instructions and JSON schema for reading the postings of a job alert mail. The only place to change the prompt.</summary>
internal static class AlertMailPrompt
{
    public const string Purpose = "alert-mail";

    /// <summary>Alert mails are long lists; more text than this rarely holds more postings.</summary>
    public const int MaxInputCharacters = 40_000;

    public const string Instructions = """
        You read a job alert mail from a job portal (StepStone, Indeed, LinkedIn, XING, the Bundesagentur für Arbeit
        and others) and list the job postings it contains. The mail may have been forwarded; then read the forwarded
        content. Links appear in the text as "label (url)".

        Rules:
        - isJobAlert: false if the mail lists no job postings (e.g. a confirmation, newsletter or account mail);
          then postings is empty.
        - portal: the job portal that sent the alert (e.g. "StepStone", "Indeed", "LinkedIn"); null if unclear.
        - postings: every job posting listed, in mail order. For each:
          - title: as written, without gender notes like "(m/w/d)".
          - company: the hiring company as written; null if the mail does not name one.
          - location: place as written; null if none.
          - remote: the remote or home office share as written ("Remote", "Hybrid", "Homeoffice möglich", "2 Tage
            Homeoffice"); null if the mail says nothing about it.
          - url: the link that opens this posting; never an unsubscribe, settings, app or tracking-pixel link; null if none.
          - snippet: the short text shown for the posting (salary, teaser, "Homeoffice möglich" …), as written; null if none.
        - Never invent data. Do not list "similar searches", ads for the portal or courses.
        """;

    public static readonly JsonElement Schema = JsonDocument.Parse("""
        {
          "type": "object",
          "properties": {
            "isJobAlert": { "type": "boolean" },
            "portal": { "type": ["string", "null"] },
            "postings": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "title": { "type": "string" },
                  "company": { "type": ["string", "null"] },
                  "location": { "type": ["string", "null"] },
                  "remote": { "type": ["string", "null"] },
                  "url": { "type": ["string", "null"] },
                  "snippet": { "type": ["string", "null"] }
                },
                "required": ["title", "company", "location", "remote", "url", "snippet"],
                "additionalProperties": false
              }
            }
          },
          "required": ["isJobAlert", "portal", "postings"],
          "additionalProperties": false
        }
        """).RootElement;

    public static string BuildInput(MailContent mail)
    {
        var text = mail.Text.Trim();
        if (text.Length > MaxInputCharacters)
        {
            text = text[..MaxInputCharacters] + "\n[The mail was cut here because it is too long.]";
        }

        return $"From: {mail.Summary.From}\nSubject: {mail.Summary.Subject}\n\n{text}";
    }
}
