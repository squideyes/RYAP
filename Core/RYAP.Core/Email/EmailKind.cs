namespace RYAP.Core.Email;

/// <summary>The emails the site sends; each has a template the crew can reword.</summary>
public enum EmailKind
{
    /// <summary>To the crew: a joke is waiting, with approve and reject links.</summary>
    NewJoke,

    /// <summary>To the teller: thanks, the joke is waiting for a look.</summary>
    Received,

    /// <summary>To the teller: the joke is on the site.</summary>
    Approved,

    /// <summary>To the teller: the joke won't be shown.</summary>
    Rejected,

    /// <summary>To the crew: someone wrote in from the Contact page.</summary>
    Message,

    /// <summary>To a new teller: click to confirm yer address, and the joke goes to the crew.</summary>
    ConfirmEmail
}
