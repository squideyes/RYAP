namespace RYAP.Core.Email;

/// <summary>The wording each email starts with, and the placeholders it can use.</summary>
public static class EmailTemplates
{
    public const string AuthorName = "AuthorName";
    public const string AuthorLocation = "AuthorLocation";
    public const string Question = "Question";
    public const string Answer = "Answer";
    public const string SiteUrl = "SiteUrl";
    public const string ApproveUrl = "ApproveUrl";
    public const string RejectUrl = "RejectUrl";
    public const string EditUrl = "EditUrl";
    public const string LinkDays = "LinkDays";
    public const string ConfirmUrl = "ConfirmUrl";
    public const string SenderName = "SenderName";
    public const string SenderEmail = "SenderEmail";
    public const string Message = "Message";

    private static readonly (string Name, string Meaning)[] Common =
    [
        (AuthorName, "the teller's name"),
        (AuthorLocation, "where the teller hails from"),
        (Question, "the joke's setup"),
        (Answer, "the zinger"),
        (SiteUrl, "the site's address")
    ];

    public static IReadOnlyList<EmailKind> All { get; } = Enum.GetValues<EmailKind>();

    /// <summary>Who gets it and when, for the crew's list of emails.</summary>
    public static string Describe(EmailKind kind) => kind switch
    {
        EmailKind.NewJoke => "To the crew, when a joke is sent in",
        EmailKind.Received => "To the teller, when their joke is sent in",
        EmailKind.ConfirmEmail => "To a new teller, to confirm their address before their joke goes to the crew",
        EmailKind.Approved => "To the teller, when their joke goes on the site",
        EmailKind.Rejected => "To the teller, when their joke is keelhauled",
        EmailKind.Message => "To the crew, when someone writes in from the Contact page",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    public static IReadOnlyList<(string Name, string Meaning)> Placeholders(EmailKind kind) => kind switch
    {
        EmailKind.NewJoke =>
        [
            .. Common,
            (ApproveUrl, "a link that approves the joke (after a confirm)"),
            (RejectUrl, "a link that rejects the joke (after a confirm)"),
            (EditUrl, "the joke in the crew's quarters, to edit it first"),
            (LinkDays, "how many days the approve and reject links work")
        ],
        EmailKind.Message =>
        [
            (SenderName, "who wrote in"),
            (SenderEmail, "their email address (replying to the email goes there too)"),
            (Message, "what they wrote"),
            (SiteUrl, "the site's address")
        ],
        EmailKind.ConfirmEmail =>
        [
            .. Common,
            (ConfirmUrl, "the link that confirms their address (after a click on a button)"),
            (LinkDays, "how many days the link works")
        ],
        _ => Common
    };

    public static EmailTemplate Default(EmailKind kind) => kind switch
    {
        EmailKind.NewJoke => new(
            "New joke from {{AuthorName}} ({{AuthorLocation}})",
            """
            Ahoy! {{AuthorName}} of {{AuthorLocation}} sent in a joke:

            Q: {{Question}}
            A: {{Answer}}

            Approve: {{ApproveUrl}}
            Reject: {{RejectUrl}}
            Edit it first: {{EditUrl}}

            The approve and reject links ask you to confirm, and work for {{LinkDays}} days.
            """),

        EmailKind.ConfirmEmail => new(
            "Confirm yer address, matey",
            """
            Ahoy {{AuthorName}},

            Thanks for sending in yer joke:

            Q: {{Question}}
            A: {{Answer}}

            Before it goes to the captain, confirm this be yer address:

            {{ConfirmUrl}}

            The link works for {{LinkDays}} days, and you only need to do this once. If you
            didn't send a joke, ignore this email and nothing more will come of it.

            Marie, R-You A Pirate
            {{SiteUrl}}
            """),

        EmailKind.Received => new(
            "Yer joke be in the hold!",
            """
            Ahoy {{AuthorName}},

            Thanks for sending in yer joke:

            Q: {{Question}}
            A: {{Answer}}

            The captain will give it a look and let you know if it makes the crossing.

            Marie, R-You A Pirate
            {{SiteUrl}}
            """),

        EmailKind.Approved => new(
            "Yer joke made the crossing!",
            """
            Ahoy {{AuthorName}},

            Good news: yer joke is aboard for all to enjoy.

            Q: {{Question}}
            A: {{Answer}}

            Have a look, and pass it on to yer mateys: {{SiteUrl}}

            Marie, R-You A Pirate
            """),

        EmailKind.Rejected => new(
            "About yer joke",
            """
            Ahoy {{AuthorName}},

            Thanks for sending in yer joke:

            Q: {{Question}}
            A: {{Answer}}

            This one won't be sailing with us, but don't let that stop you sending more.

            Marie, R-You A Pirate
            {{SiteUrl}}
            """),

        EmailKind.Message => new(
            "A message in a bottle from {{SenderName}}",
            """
            {{SenderName}} ({{SenderEmail}}) wrote in from the Contact page:

            {{Message}}

            Reply to this email to answer them.
            """),

        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };
}
