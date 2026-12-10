namespace RYAP.Core;

/// <summary>What the Contribute page tells the visitor.</summary>
public enum ContributionResult
{
    /// <summary>The joke went to the crew.</summary>
    Accepted,

    /// <summary>The joke is saved, and waits for its teller to click the link emailed to them.</summary>
    ConfirmEmail,

    DuplicateQuestion,
    Invalid,
    Failed
}
