namespace RYAP.Core;

public enum EditOutcome
{
    Saved,
    NotFound,

    /// <summary>Another joke already asks that question.</summary>
    DuplicateQuestion
}
