using System.Data;
using NUnit.Framework;
using Shop.Transactions;
using Spring.Testing.NUnit;

namespace Shop.Tests;

#region transactional-test
// Each test runs in a transaction that is rolled back.
[TestFixture]
public class AccountsTests : AbstractTransactionalDbProviderSpringContextTests
{
    // XML only: there is no way to name a [Configuration] class here.
    protected override string[] ConfigLocations => ["file://~/Data/transactions.xml"];

    // Set by type before each test.
    public IAccounts Accounts { get; set; }

    protected override void OnSetUpBeforeTransaction() =>
        AdoTemplate.ExecuteNonQuery(CommandType.Text, "create table if not exists account(name text); delete from account");

    [Test, Repeat(2)]
    public void AddsAnAccount()
    {
        Accounts.Add("in a test", fail: false);

        Assert.That(Accounts.Count(), Is.EqualTo(1));
    }

    [Test]
    public void EarlierTestsLeftNothing() => Assert.That(Accounts.Count(), Is.Zero);
}
#endregion
