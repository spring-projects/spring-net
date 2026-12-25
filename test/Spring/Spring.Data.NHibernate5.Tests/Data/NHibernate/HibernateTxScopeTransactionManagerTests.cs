/*
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Data;
using FakeItEasy;
using NHibernate;
using NUnit.Framework;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Transaction;
using Spring.Transaction.Support;

namespace Spring.Data.NHibernate;

/// <summary>
/// Tests for <see cref="HibernateTxScopeTransactionManager"/> that need no database.
/// </summary>
[TestFixture]
public class HibernateTxScopeTransactionManagerTests
{
    [Test]
    public void TransactionScopeIsDisposedWhenHibernateTransactionFailsToBegin()
    {
        ISessionFactory sessionFactory = A.Fake<ISessionFactory>();
        ISession session = A.Fake<ISession>();
        Exception failure = new ArgumentException("Isolation level not supported");
        A.CallTo(() => sessionFactory.OpenSession()).Returns(session);
        A.CallTo(() => session.BeginTransaction(IsolationLevel.ReadCommitted)).Throws(failure);

        HibernateTxScopeTransactionManager tm = new HibernateTxScopeTransactionManager(sessionFactory);

        Assert.That(
            () => tm.GetTransaction(new DefaultTransactionDefinition()),
            Throws.TypeOf<CannotCreateTransactionException>().With.InnerException.SameAs(failure));

        Assert.That(System.Transactions.Transaction.Current, Is.Null, "Ambient transaction left on the thread");
        A.CallTo(() => session.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void TransactionInsideAdoTransactionIsRefused()
    {
        IDbProvider dbProvider = A.Fake<IDbProvider>();
        ISessionFactory sessionFactory = A.Fake<ISessionFactory>();

        AdoPlatformTransactionManager adoTm = new AdoPlatformTransactionManager(dbProvider);
        adoTm.TransactionSynchronization = TransactionSynchronizationState.Always;
        HibernateTxScopeTransactionManager tm = new HibernateTxScopeTransactionManager(sessionFactory);
        tm.DbProvider = dbProvider;

        ITransactionStatus adoStatus = adoTm.GetTransaction(new DefaultTransactionDefinition());
        try
        {
            Assert.That(
                () => tm.GetTransaction(new DefaultTransactionDefinition()),
                Throws.TypeOf<IllegalTransactionStateException>().With.Message.StartsWith("Pre-bound ADO.NET Connection found"));

            Assert.That(TransactionSynchronizationManager.SynchronizationActive, Is.True, "Synchronization of the ADO.NET transaction resumed");
            Assert.That(System.Transactions.Transaction.Current, Is.Null, "Ambient transaction left on the thread");
        }
        finally
        {
            adoTm.Rollback(adoStatus);
        }

        A.CallTo(() => sessionFactory.OpenSession()).MustNotHaveHappened();
    }
}
