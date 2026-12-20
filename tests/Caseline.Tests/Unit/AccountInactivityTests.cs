using Caseline.Domain.Accounts;

namespace Caseline.Tests.Unit;

[TestFixture]
[Category("REQ-13")]
public class AccountInactivityTests
{
    private static readonly DateTimeOffset Now = new(2027, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void An_account_that_never_signed_in_counts_from_when_it_was_created()
    {
        var created = Now.AddDays(-90);

        Assert.That(AccountInactivity.LastActiveAt(created, null, null), Is.EqualTo(created));
    }

    [Test]
    public void The_most_recent_of_created_signed_in_and_re_enabled_counts()
    {
        var created = Now.AddDays(-300);
        var signedIn = Now.AddDays(-200);
        var enabled = Now.AddDays(-5);

        Assert.Multiple(() =>
        {
            Assert.That(AccountInactivity.LastActiveAt(created, signedIn, null), Is.EqualTo(signedIn));
            Assert.That(AccountInactivity.LastActiveAt(created, signedIn, enabled), Is.EqualTo(enabled));
            Assert.That(AccountInactivity.LastActiveAt(created, enabled, signedIn), Is.EqualTo(enabled),
                "order of the two optional dates does not matter");
        });
    }

    [Test]
    public void Ninety_full_days_is_inactive_and_a_minute_less_is_not()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AccountInactivity.IsInactive(Now.AddDays(-90), Now, 90), Is.True);
            Assert.That(AccountInactivity.IsInactive(Now.AddDays(-90).AddMinutes(1), Now, 90), Is.False);
            Assert.That(AccountInactivity.IsInactive(Now, Now, 90), Is.False);
        });
    }

    [Test]
    public void The_maximum_is_the_ninety_days_in_ENT_201()
    {
        Assert.That(AccountInactivity.MaximumDays, Is.EqualTo(90));
    }
}
