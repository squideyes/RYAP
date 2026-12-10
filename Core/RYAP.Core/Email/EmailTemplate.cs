namespace RYAP.Core.Email;

/// <summary>
/// An email's wording. <c>{{Name}}</c> placeholders are filled in when it's sent; a blank line
/// starts a new paragraph, and web addresses become links.
/// </summary>
public sealed record EmailTemplate(string Subject, string Body);
