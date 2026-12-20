using JlptTrainer.Application.Auth.Commands.Register;
using JlptTrainer.Application.Auth.Commands.ChangePassword;
using JlptTrainer.Application.Auth.Commands.ResetPassword;

namespace JlptTrainer.Application.UnitTests.Auth;

public class PasswordValidatorTests
{
    public static TheoryData<string, bool> Passwords => new()
    {
        { "Ab12345", false },
        { "Ab123456", true },
        { "abcdefg1", false },
        { "Abcdefgh", false },
        { new string('あ', 23) + "Ab1", true },
        { new string('あ', 23) + "Ab1x", false }
    };

    [Theory]
    [MemberData(nameof(Passwords))]
    public void PasswordRules_ApplyToCorrectFieldInAllThreeFlows(string password, bool valid)
    {
        var registration = new RegisterCommandValidator().Validate(new RegisterCommand("test@example.invalid", password, "Learner"));
        var change = new ChangePasswordCommandValidator().Validate(new ChangePasswordCommand("OldPassword1", password));
        var reset = new ResetPasswordCommandValidator().Validate(new ResetPasswordCommand(new string('A', 64), password));
        Assert.Equal(valid, registration.IsValid);
        Assert.Equal(valid, change.IsValid);
        Assert.Equal(valid, reset.IsValid);
        if (!valid)
        {
            Assert.All(registration.Errors, error => Assert.Equal("Password", error.PropertyName));
            Assert.All(change.Errors, error => Assert.Equal("NewPassword", error.PropertyName));
            Assert.All(reset.Errors, error => Assert.Equal("NewPassword", error.PropertyName));
        }
    }
}
