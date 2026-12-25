/*
 * Copyright © 2002-2011 the original author or authors.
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
using System.Net;
using System.Net.Sockets;
using FakeItEasy;
using FirebirdSql.Data.FirebirdClient;
using Npgsql;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Dao;
using Spring.Data.Generic;
using Spring.Data.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Config;
using Spring.Threading;

namespace Spring.Data.Common;

/// <summary>
/// Test for loading of DbProviders
/// </summary>
/// <author>Mark Pollack (.NET)</author>
[TestFixture]
public class DbProviderFactoryTests
{
    public class AsyncTestDbProviderFactory : AsyncTestTask
    {
        private readonly string providerName;

        public AsyncTestDbProviderFactory(int iterations, string providerName)
            : base(iterations)
        {
            this.providerName = providerName;
        }

        public override void DoExecute()
        {
            object result = DbProviderFactory.GetDbProvider(providerName);
            Assert.That(result, Is.Not.Null);
        }
    }

    private IApplicationContext ctx;

    [SetUp]
    public void SetUp()
    {
        //Other tests in this assembly will have already initialized the internal context that is part of DbProviderFactory
        //Reset it back to null so that tests for specifying additional database providers will be able 're-initialize'
        //the internal Context of DbProviderFactory.
        //Spring.Objects.Factory.Xml.NamespaceParserRegistry.RegisterParser(typeof(Spring.Data.Config.DatabaseNamespaceParser));
        AdditionalDbProviders.Reset();

        ctx = new XmlApplicationContext("assembly://Spring.Data.Tests/Spring.Data.Common/DbProviderFactoryTests.xml");
    }

    [TearDown]
    public void TearDown()
    {
        ctx?.Dispose();
    }

    [Test]
    public void ThreadSafety()
    {
#if NETCOREAPP
            const string providerName = "SqlServer";
#else
        const string providerName = "SqlServer-2.0";
#endif

        AsyncTestTask t1 = new AsyncTestDbProviderFactory(1000, providerName).Start();
        AsyncTestTask t2 = new AsyncTestDbProviderFactory(1000, providerName).Start();
        AsyncTestTask t3 = new AsyncTestDbProviderFactory(1000, providerName).Start();
        AsyncTestTask t4 = new AsyncTestDbProviderFactory(1000, providerName).Start();

        t1.AssertNoException();
        t2.AssertNoException();
        t3.AssertNoException();
        t4.AssertNoException();
    }

    [Test]
    public void AdditionalResourceName()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("Test-SqlServer-2.0");
        Assert.That(provider, Is.Not.Null);
    }

    [Test]
    public void BadErrorExpression()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("Test-SqlServer-2.0-BadErrorCodeExpression");
        Assert.That(provider, Is.Not.Null);
        string errorCode = provider.ExtractError(new Exception("foo"));
        Assert.That(errorCode, Is.EqualTo("156"));
    }

    /// <summary>
    /// With these names, one configuration file can serve .NET Framework and modern .NET.
    /// </summary>
    [TestCase("MicrosoftSqlServer")]
    [TestCase("Microsoft.Data.SqlClient")]
    [TestCase("MySql.Data")]
    [TestCase("Npgsql")]
    [TestCase("SQLite")]
    [TestCase("Firebird")]
    [TestCase("Oracle")]
    public void NameOfCurrentDriverIsInBothLists(string name)
    {
        Assert.That(DbProviderFactory.ApplicationContext.ContainsObject(name), Is.True);
    }

    [Test]
    public void CurrentSQLiteDriverNeedsNoBindingRedirect()
    {
#if NETFRAMEWORK
        // This name asks for 1.0.80.0. As long as it fails, no redirect helps the other one.
        Assert.That(() => DbProviderFactory.GetDbProvider("System.Data.SQLite"), Throws.InstanceOf<UnsatisfiedDependencyException>());
#endif

        IDbProvider provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=:memory:";
        IDbParameters parameters = new DbParameters(provider);
        parameters.Add("Answer", DbType.Int32).Value = 42;

        object answer = new AdoTemplate(provider).ExecuteScalar(CommandType.Text, "select :Answer", parameters);

        Assert.That(answer, Is.EqualTo(42));
    }

    [Test]
    public void ErrorOfCurrentNpgsqlDriverIsTranslated()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("Npgsql");
        PostgresException duplicateKey = new PostgresException("duplicate key", "ERROR", "ERROR", "23505");

        DataAccessException translated = new ErrorCodeExceptionTranslator(provider).Translate("task", "sql", duplicateKey);

        Assert.That(translated, Is.InstanceOf<DataIntegrityViolationException>());
        Assert.That(translated.InnerException, Is.SameAs(duplicateKey));
    }

    [Test]
    public void ErrorOfCurrentNpgsqlDriverWithoutAnswerOfServerHasNoCode()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("Npgsql");

        Assert.That(provider.ExtractError(new NpgsqlException("connection lost")), Is.Empty);
    }

    [Test]
    public void ErrorOfCurrentFirebirdDriverIsTranslated()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("Firebird");
        TcpListener server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        try
        {
            // FbException has no public constructor. A server that hangs up makes the driver throw one.
            _ = server.AcceptTcpClientAsync().ContinueWith(client => client.Result.Close(), TaskContinuationOptions.OnlyOnRanToCompletion);
            int port = ((IPEndPoint) server.LocalEndpoint).Port;
            provider.ConnectionString = $"DataSource=127.0.0.1;Port={port};User=u;Password=p;Database=d;Pooling=false";
            using IDbConnection connection = provider.CreateConnection();

            FbException exception = Assert.Throws<FbException>(() => connection.Open());

            DataAccessException translated = new ErrorCodeExceptionTranslator(provider).Translate("task", "sql", exception);
            Assert.That(translated, Is.InstanceOf<DataAccessResourceFailureException>());
        }
        finally
        {
            server.Stop();
        }
    }

    /// <summary>
    /// The codes are the SQLSTATEs that Firebird 3 and 5 gave for these errors.
    /// </summary>
    [TestCase("42000", typeof(BadSqlGrammarException), Description = "syntax error, unknown table or column")]
    [TestCase("23000", typeof(DataIntegrityViolationException), Description = "primary, unique or foreign key, not null, check")]
    [TestCase("28000", typeof(PermissionDeniedDataAccessException), Description = "no permission for a table, wrong password")]
    [TestCase("40001", typeof(DeadlockLoserDataAccessException), Description = "deadlock, conflict with a concurrent update")]
    [TestCase("08001", typeof(DataAccessResourceFailureException), Description = "no such database")]
    [TestCase("HY000", typeof(UncategorizedAdoException), Description = "exception of a stored procedure")]
    public void SqlStateOfFirebirdIsTranslated(string sqlState, Type expected)
    {
        IDbProvider provider = A.Fake<IDbProvider>();
        A.CallTo(() => provider.DbMetadata).Returns(DbProviderFactory.GetDbProvider("Firebird").DbMetadata);
        A.CallTo(() => provider.IsDataAccessException(A<Exception>._)).Returns(true);
        A.CallTo(() => provider.ExtractError(A<Exception>._)).Returns(sqlState);

        DataAccessException translated = new ErrorCodeExceptionTranslator(provider).Translate("task", "sql", new Exception());

        Assert.That(translated, Is.TypeOf(expected));
    }

    [Test]
    public void EveryViolatedConstraintOfOracleIsTranslated()
    {
        string[] names = NamesOfDefinitions(name => name.StartsWith("Oracle", StringComparison.Ordinal));

        Assert.That(names, Does.Contain("Oracle"));
        foreach (string name in names)
        {
            // not null, check, foreign key without its parent, foreign key with children
            Assert.That(CodesOfDefinition(name, "DataIntegrityViolationCodes"), Is.SupersetOf(new[] { "1400", "2290", "2291", "2292" }), name);
        }
    }

    /// <summary>
    /// SqlServerConstraintTests in Spring.Data.Integration.Tests gets these codes from a server.
    /// </summary>
    [Test]
    public void EveryViolatedConstraintOfSqlServerIsTranslated()
    {
        // SQL Server Compact is another database, and its definition has no codes.
        string[] names = NamesOfDefinitions(name => name == "MicrosoftSqlServer"
            || (name.StartsWith("SqlServer", StringComparison.Ordinal) && !name.StartsWith("SqlServerCe", StringComparison.Ordinal)));

        Assert.That(names, Does.Contain("MicrosoftSqlServer").And.Some.StartsWith("SqlServer"));
        foreach (string name in names)
        {
            // not null, foreign key or check
            Assert.That(CodesOfDefinition(name, "DataIntegrityViolationCodes"), Is.SupersetOf(new[] { "515", "547" }), name);
            // unique index, primary key or unique constraint
            Assert.That(CodesOfDefinition(name, "DuplicateKeyCodes"), Is.EquivalentTo(new[] { "2601", "2627" }), name);
        }
    }

    private static IConfigurableListableObjectFactory Definitions =>
        ((IConfigurableApplicationContext) DbProviderFactory.ApplicationContext).ObjectFactory;

    private static string[] NamesOfDefinitions(Func<string, bool> predicate) =>
        Definitions.GetObjectDefinitionNames().Where(predicate).ToArray();

    /// <summary>
    /// Creating the provider would need its driver, so this reads the definition.
    /// </summary>
    private static string[] CodesOfDefinition(string name, string property)
    {
        ConstructorArgumentValues arguments = Definitions.GetObjectDefinition(name).ConstructorArgumentValues;
        IObjectDefinition metadata = ((ObjectDefinitionHolder) arguments.GetNamedArgumentValue("dbMetaData").Value).ObjectDefinition;
        string codes = (string) metadata.PropertyValues.GetPropertyValue("ErrorCodes." + property)?.Value;

        return codes?.Split(',') ?? [];
    }

    [TestCase("selec 1", typeof(BadSqlGrammarException))]
    [TestCase("select * from Unknown", typeof(BadSqlGrammarException))]
    [TestCase("create temp table T (Id integer primary key); insert into T values (1); insert into T values (1)", typeof(DataIntegrityViolationException))]
    [TestCase("create temp table T (Name text not null); insert into T values (null)", typeof(DataIntegrityViolationException))]
    public void ErrorOfSQLiteIsTranslated(string sql, Type expected)
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=:memory:";

        Assert.That(() => new AdoTemplate(provider).ExecuteNonQuery(CommandType.Text, sql), Throws.TypeOf(expected));
    }

    [Test]
    public void FileThatIsNoSQLiteDatabaseIsResourceFailure()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, new string('x', 1024));
            IDbProvider provider = DbProviderFactory.GetDbProvider("SQLite");
            provider.ConnectionString = $"Data Source={file};Pooling=False";

            Assert.That(() => new AdoTemplate(provider).ExecuteScalar(CommandType.Text, "select count(*) from sqlite_master"),
                Throws.TypeOf<DataAccessResourceFailureException>());
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>
    /// An application may have described a driver itself, under a name that the built-in list didn't have then.
    /// On modern .NET, Microsoft.Data.SqlClient is an alias in the list, which such a description can't replace.
    /// </summary>
#if NETFRAMEWORK
    [TestCase("Microsoft.Data.SqlClient")]
#endif
    [TestCase("MySql.Data")]
    [TestCase("Npgsql")]
    public void OwnDescriptionReplacesNameOfCurrentDriver(string name)
    {
        using (new AdditionalDbProviders("assembly://Spring.Data.Tests/Spring.Data.Common/OwnDriverDescriptions.xml"))
        {
            Assert.That(DbProviderFactory.GetDbProvider(name).DbMetadata.ProductName, Is.EqualTo("Own description"));
        }
    }

#if !NETCOREAPP
    [Test]
    public void DefaultInstanceWithSqlServer20()
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US", false);
        //IApplicationContext ctx = DbProviderFactory.ApplicationContext;
        //Assert.That(ctx, Is.Not.Null);
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR", false);
        IDbProvider provider = DbProviderFactory.GetDbProvider("SqlServer-2.0");
        AssertIsSqlServer2005(provider);
        provider = DbProviderFactory.GetDbProvider("System.Data.SqlClient");
        AssertIsSqlServer2005(provider);
        Assert.That(provider.ConnectionString, Is.Null);
        Assert.That(provider.CreateCommand(), Is.Not.Null);
        Assert.That(provider.CreateCommandBuilder(), Is.Not.Null);
        Assert.That(provider.CreateConnection(), Is.Not.Null);
        Assert.That(provider.CreateDataAdapter(), Is.Not.Null);
        Assert.That(provider.CreateParameter(), Is.Not.Null);
        Assert.That(provider.CreateParameterName("Foo"), Is.EqualTo("@Foo"));
    }

    [Test]
    public void DefaultInstanceWithOleDb20()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("OleDb-2.0");
        Assert.That(provider.DbMetadata.ProductName, Is.EqualTo("OleDb, provider V2.0.0.0 in framework .NET V2"));
        Assert.That(provider.CreateCommand(), Is.Not.Null);
        Assert.That(provider.CreateCommandBuilder(), Is.Not.Null);
        Assert.That(provider.CreateConnection(), Is.Not.Null);
        Assert.That(provider.CreateDataAdapter(), Is.Not.Null);
        Assert.That(provider.CreateParameter(), Is.Not.Null);
        Assert.That(provider.CreateParameterName("Foo"), Is.EqualTo("?"));
    }

    [Test]
    public void DefaultInstanceWithMicrosoftOracleClient20()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("OracleClient-2.0");
        Assert.That(provider.DbMetadata.ProductName, Is.EqualTo("Oracle, Microsoft provider V2.0.0.0"));
        Assert.That(provider.CreateCommand(), Is.Not.Null);
        Assert.That(provider.CreateCommandBuilder(), Is.Not.Null);
        Assert.That(provider.CreateConnection(), Is.Not.Null);
        Assert.That(provider.CreateDataAdapter(), Is.Not.Null);
        Assert.That(provider.CreateParameter(), Is.Not.Null);
        Assert.That(provider.CreateParameterName("Foo"), Is.EqualTo(":Foo"));
    }

    [Test]
    public void DefaultInstanceWithOleDb40()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("OleDb-4.0");
        Assert.That(provider.DbMetadata.ProductName, Is.EqualTo("OleDb, provider V4.0.0.0 in framework .NET V4"));
        Assert.That(provider.CreateCommand(), Is.Not.Null);
        Assert.That(provider.CreateCommandBuilder(), Is.Not.Null);
        Assert.That(provider.CreateConnection(), Is.Not.Null);
        Assert.That(provider.CreateDataAdapter(), Is.Not.Null);
        Assert.That(provider.CreateParameter(), Is.Not.Null);
        Assert.That(provider.CreateParameterName("Foo"), Is.EqualTo("?"));
    }

    [Test]
    public void DefaultInstanceWithSqlServer40()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("SqlServer-4.0");
        AssertIsSqlServer40(provider);
        Assert.That(provider.ConnectionString, Is.Null);
        Assert.That(provider.CreateCommand(), Is.Not.Null);
        Assert.That(provider.CreateCommandBuilder(), Is.Not.Null);
        Assert.That(provider.CreateConnection(), Is.Not.Null);
        Assert.That(provider.CreateDataAdapter(), Is.Not.Null);
        Assert.That(provider.CreateParameter(), Is.Not.Null);
        Assert.That(provider.CreateParameterName("Foo"), Is.EqualTo("@Foo"));
    }

    [Test]
    public void TestSqlServer20Names()
    {
        //Initialize internal application context. factory
        DbProviderFactory.GetDbProvider("SqlServer-2.0");
        IApplicationContext ctx = DbProviderFactory.ApplicationContext;
        var dbProviderNames = ctx.GetObjectNamesForType(typeof (IDbProvider));
        Assert.That(dbProviderNames.Count > 0, Is.True);
    }
#endif

    [Test]
    public void DefaultInstanceWithOracleClient10_20()
    {
        if (Type.GetType("Oracle.DataAccess.Client.OracleConnection, Oracle.DataAccess, Version=2.102.2.20, Culture=neutral, PublicKeyToken=89b483f429c47342") == null)
        {
            Assert.Inconclusive("oracle data access libs not found, skipping test");
        }

        AssertOracleProvider("OracleODP-2.0", "Oracle, Oracle provider V2.102.2.20");
    }

    [Test]
    public void DefaultInstanceWithOracleClient11_20()
    {
        if (Type.GetType("Oracle.DataAccess.Client.OracleConnection, Oracle.DataAccess, Version=2.112.3.0, Culture=neutral, PublicKeyToken=89b483f429c47342") == null)
        {
            Assert.Inconclusive("oracle data access libs not found, skipping test");
        }

        AssertOracleProvider("OracleODP-11-2.0", "Oracle, Oracle provider V2.112.3.0");
    }

    [Test]
    public void DefaultInstanceWithOracleClient12_20()
    {
        if (Type.GetType("Oracle.DataAccess.Client.OracleConnection, Oracle.DataAccess, Version=2.121.1.0, Culture=neutral, PublicKeyToken=89b483f429c47342") == null)
        {
            Assert.Inconclusive("oracle data access libs not found, skipping test");
        }

        AssertOracleProvider("OracleODP-12-2.0", "Oracle, Oracle provider V2.121.1.0");
    }

    [Test]
    public void DefaultInstanceWithOracleClient12_40()
    {
        if (Type.GetType("Oracle.DataAccess.Client.OracleConnection, Oracle.DataAccess, Version=4.121.1.0, Culture=neutral, PublicKeyToken=89b483f429c47342") == null)
        {
            Assert.Inconclusive("oracle data access libs not found, skipping test");
        }

        AssertOracleProvider("OracleODP-12-4.0", "Oracle, Oracle provider V4.121.1.0");
    }

    [Test]
    public void DefaultInstanceWithOracleManagedClient11_40()
    {
        if (Type.GetType("Oracle.ManagedDataAccess.Client.OracleConnection, Oracle.ManagedDataAccess, Version=4.121.1.0, Culture=neutral, PublicKeyToken=89b483f429c47342") == null)
        {
            Assert.Inconclusive("oracle data access libs not found, skipping test");
        }

        AssertOracleProvider("OracleODP-Managed-12-4.0", "Oracle, Oracle Managed provider V4.121.1.0");
    }

    private static void AssertOracleProvider(string providerName, string productName)
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider(providerName);
        Assert.That(provider.DbMetadata.ProductName, Is.EqualTo(productName));

        var command = provider.CreateCommand();
        Assert.That(command, Is.Not.Null);

        // check if parameter has readable BindByName property
        var property = command.GetType().GetProperty("BindByName");
        if (property != null)
        {
            var bindByNameValue = property.GetValue(command, null);
            Assert.That(bindByNameValue, Is.EqualTo(provider.DbMetadata.BindByName), "BindByName had wrong value");
        }

        Assert.That(provider.CreateCommandBuilder(), Is.Not.Null);
        Assert.That(provider.CreateConnection(), Is.Not.Null);
        Assert.That(provider.CreateDataAdapter(), Is.Not.Null);
        Assert.That(provider.CreateParameter(), Is.Not.Null);
        Assert.That(provider.CreateParameterName("Foo"), Is.EqualTo(":Foo"));
    }

    /*
    [Test]
    public void DefaultInstanceWithMySql()
    {
        DbProviderFactory.DBPROVIDER_ADDITIONAL_RESOURCE_NAME =
            "assembly://Spring.Data.Tests/Spring.Data.Common/AdditionalProviders.xml";
        IDbProvider provider = DbProviderFactory.GetDbProvider("MySqlPersonal");
        Assert.That(provider.DbMetadata.ProductName, Is.EqualTo("MySQL, MySQL provider 1.0.7.30072"));

    }

    */

    private void AssertIsSqlServer2005(IDbProvider provider)
    {
        Assert.That(provider.DbMetadata.ProductName,
            Is.EqualTo("Microsoft SQL Server, provider V2.0.0.0 in framework .NET V2.0"));
        AssertCommonSqlServerErrorCodes(provider);
    }

    private void AssertIsSqlServer40(IDbProvider provider)
    {
        Assert.That(provider.DbMetadata.ProductName,
            Is.EqualTo("Microsoft SQL Server, provider V4.0.0.0 in framework .NET V4.0"));
        AssertCommonSqlServerErrorCodes(provider);
    }

    private static void AssertCommonSqlServerErrorCodes(IDbProvider provider)
    {
        ErrorCodes codes = provider.DbMetadata.ErrorCodes;
        Assert.That(codes.BadSqlGrammarCodes.Length > 0, Is.True);
        Assert.That(codes.DataIntegrityViolationCodes.Length > 0, Is.True);
        // This had better be a Bad SQL Grammar code
        Assert.That(Array.IndexOf(codes.BadSqlGrammarCodes, "156") >= 0, Is.True);
        // This had better NOT be
        Assert.That(Array.IndexOf(codes.BadSqlGrammarCodes, "1xx56") >= 0, Is.False);
    }
}
