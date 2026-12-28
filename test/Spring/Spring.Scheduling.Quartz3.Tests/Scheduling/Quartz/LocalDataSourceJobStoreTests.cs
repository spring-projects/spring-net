/*
 * Copyright 2002-2026 the original author or authors.
 *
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
using System.Data.Common;
using FakeItEasy;
using NUnit.Framework;
using Quartz;
using Quartz.Impl;
using Quartz.Impl.AdoJobStore;
using Spring.Data.Core;
using Spring.Data.Support;
using Spring.Transaction.Support;
using IDbProvider = Spring.Data.Common.IDbProvider;

namespace Spring.Scheduling.Quartz;

/// <summary>
/// Which connections the job store closes. Quartz closes them after an await, so usually on another thread than the one
/// of the transaction, and these tests do the same.
/// </summary>
[TestFixture]
public class LocalDataSourceJobStoreTests
{
    private IDbProvider _dbProvider;
    private DbConnection _connection;
    private JobStoreForTest _store;

    [SetUp]
    public void SetUp()
    {
        _connection = A.Fake<DbConnection>();
        _dbProvider = A.Fake<IDbProvider>();
        A.CallTo(() => _dbProvider.CreateConnection()).Returns(_connection);
        A.CallTo(() => _dbProvider.DbMetadata.ParameterDbType).Returns(typeof(DbType));

        var factory = new SchedulerFactoryObject
        {
            SchedulerFactoryType = typeof(FactoryWithJobStore),
            DbProvider = _dbProvider,
            JobFactory = null
        };
        factory.AfterPropertiesSet();
        _store = FactoryWithJobStore.Store;
    }

    [TearDown]
    public void TearDown()
    {
        FactoryWithJobStore.Store = null;
        _connection.Dispose();
    }

    [Test]
    public void TheConnectionOfATransactionStaysOpen()
    {
        new TransactionTemplate(new AdoPlatformTransactionManager(_dbProvider)).Execute(_ =>
        {
            ConnectionAndTransactionHolder holder = _store.Get();
            Assert.That(holder.Connection, Is.SameAs(_connection));

            OnAnotherThread(() => _store.Close(holder));

            Assert.That(Disposed, Is.False);
            return null;
        });

        Assert.That(TransactionSynchronizationManager.HasResource(_dbProvider), Is.False);
    }

    [Test]
    public void TheConnectionOfATransactionThatFailsStaysOpenUntilTheRollback()
    {
        Assert.That(() => new TransactionTemplate(new AdoPlatformTransactionManager(_dbProvider)).Execute(_ =>
        {
            ConnectionAndTransactionHolder holder = _store.Get();
            OnAnotherThread(() => _store.Close(holder));
            Assert.That(Disposed, Is.False);
            throw new InvalidOperationException("roll back");
        }), Throws.InvalidOperationException);

        Assert.That(TransactionSynchronizationManager.HasResource(_dbProvider), Is.False);
    }

    [Test]
    public void AConnectionThatIsKeptForATransactionScopeStaysOpenUntilItsEnd()
    {
        var manager = new TxScopeTransactionManager { TransactionSynchronization = TransactionSynchronizationState.Always };

        new TransactionTemplate(manager).Execute(_ =>
        {
            ConnectionAndTransactionHolder holder = _store.Get();
            OnAnotherThread(() => _store.Close(holder));

            Assert.That(Disposed, Is.False);
            Assert.That(ConnectionUtils.GetConnection(_dbProvider), Is.SameAs(_connection), "the next one to ask gets the same");
            ConnectionUtils.DisposeConnection(_connection, _dbProvider);
            return null;
        });

        Assert.That(Disposed, Is.True);
    }

    [Test]
    public void AConnectionWithoutATransactionIsClosed()
    {
        ConnectionAndTransactionHolder holder = _store.Get();
        Assert.That(Disposed, Is.False);

        OnAnotherThread(() => _store.Close(holder));

        Assert.That(Disposed, Is.True);
    }

    [Test]
    public void AConnectionOfSomebodyElseIsClosedDuringATransaction()
    {
        using DbConnection other = A.Fake<DbConnection>();

        new TransactionTemplate(new AdoPlatformTransactionManager(_dbProvider)).Execute(_ =>
        {
            _store.Close(new ConnectionAndTransactionHolder(other, null));
            Assert.That(Disposed, Is.False);
            return null;
        });

        A.CallTo(other).Where(call => call.Method.Name == "Dispose").MustHaveHappened();
    }

    private bool Disposed => Fake.GetCalls(_connection).Any(call => call.Method.Name == "Dispose");

    private static void OnAnotherThread(Action action)
    {
        var thread = new Thread(() => action());
        thread.Start();
        thread.Join();
    }

    private sealed class JobStoreForTest : LocalDataSourceJobStore
    {
        public ConnectionAndTransactionHolder Get() => GetNonManagedTXConnection();

        public void Close(ConnectionAndTransactionHolder holder) => CloseConnection(holder);
    }

    /// <summary>
    /// Creates the job store while the <see cref="SchedulerFactoryObject"/> offers its provider, as Quartz does.
    /// </summary>
    private sealed class FactoryWithJobStore : StdSchedulerFactory
    {
        public static JobStoreForTest Store { get; set; }

        public override Task<IScheduler> GetScheduler(CancellationToken cancellationToken = default)
        {
            Store = new JobStoreForTest { InstanceName = "LocalDataSourceJobStoreTests" };
            return Task.FromResult(A.Fake<IScheduler>());
        }
    }
}
