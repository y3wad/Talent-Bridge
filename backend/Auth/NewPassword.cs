using System.ComponentModel.DataAnnotations;

namespace backend.Auth;

/// <summary>
/// On a password that somebody chooses (D129): the password standard. When the same body has the person's email and name, they
/// may not be in it; otherwise the service checks that with <see cref="NewPassword.PersonalProblem"/>.
/// </summary>
public sealed class NewPasswordAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not string { Length: > 0 } password)
            return ValidationResult.Success; // [Required] says it
        var broken = PasswordStandard.Broken(password, TextOf(context, "Email"), TextOf(context, "FullName") ?? TextOf(context, "Name"));
        return broken.Count == 0 ? ValidationResult.Success : new ValidationResult(NewPassword.Problem(broken[0]), [context.MemberName ?? "Password"]);
    }

    private static string? TextOf(ValidationContext context, string property) =>
        context.ObjectInstance.GetType().GetProperty(property)?.GetValue(context.ObjectInstance) as string;
}

/// <summary>What the API answers when a new password breaks the standard (D129): the first rule it breaks.</summary>
public static class NewPassword
{
    public const string Personal = "The new password must not contain the name or the email address of its owner.";

    /// <summary>Null when the password has nothing of the person in it.</summary>
    public static string? PersonalProblem(string password, string email, string? name) =>
        PasswordStandard.IsPersonal(password, email, name) ? Personal : null;

    public static string Problem(PasswordRule rule) => rule switch
    {
        PasswordRule.Length => "The new password needs at least 8 characters.",
        PasswordRule.CapitalLetter => "The new password needs a capital letter, A to Z.",
        PasswordRule.SmallLetter => "The new password needs a small letter, a to z.",
        PasswordRule.Number => "The new password needs a number, 0 to 9.",
        PasswordRule.EnglishLetters => "The letters of the new password must be English.",
        PasswordRule.NotCommon => "The new password is one of the most common ones.",
        _ => Personal
    };
}
