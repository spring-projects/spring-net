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
using NUnit.Framework;
using Spring.Dao;
using Spring.Data.Common;
using Spring.Data.Generic;
using Spring.IntegrationTests;

namespace Spring.Data;

/// <summary>
/// The exceptions for statements that violate a constraint in SQL Server.
/// </summary>
[TestFixture]
public class SqlServerConstraintTests
{
    private AdoTemplate _adoTemplate;

    [OneTimeSetUp]
    public void CreateTables()
    {
        IDbProvider provider = DbProviderFactory.GetDbProvider("System.Data.SqlClient");
        provider.ConnectionString = SqlServerTestEnvironment.GetConnectionString("Spring");
        _adoTemplate = new AdoTemplate(provider);

        _adoTemplate.ExecuteNonQuery(CommandType.Text, """
            create table ConstraintCustomer
            (
                Id int not null primary key,
                Email varchar(50) not null unique,
                Number int not null,
                Age int not null check (Age >= 0)
            );
            create unique index ConstraintCustomerNumber on ConstraintCustomer (Number);
            create table ConstraintOrder
            (
                Id int not null primary key,
                CustomerId int not null references ConstraintCustomer
            );
            insert into ConstraintCustomer values (1, 'ada@example.com', 1, 30);
            insert into ConstraintOrder values (1, 1);
            """);
    }

    [OneTimeTearDown]
    public void DropTables()
    {
        _adoTemplate.ExecuteNonQuery(CommandType.Text, "drop table ConstraintOrder; drop table ConstraintCustomer");
    }

    [TestCase("insert into ConstraintCustomer values (2, null, 2, 30)", 515, typeof(DataIntegrityViolationException), Description = "not null")]
    [TestCase("insert into ConstraintCustomer values (2, 'bob@example.com', 2, -1)", 547, typeof(DataIntegrityViolationException), Description = "check")]
    [TestCase("insert into ConstraintOrder values (2, 99)", 547, typeof(DataIntegrityViolationException), Description = "foreign key without its parent")]
    [TestCase("delete from ConstraintCustomer", 547, typeof(DataIntegrityViolationException), Description = "foreign key with children")]
    [TestCase("insert into ConstraintCustomer values (2, 'bob@example.com', 1, 30)", 2601, typeof(DuplicateKeyException), Description = "unique index")]
    [TestCase("insert into ConstraintCustomer values (1, 'bob@example.com', 2, 30)", 2627, typeof(DuplicateKeyException), Description = "primary key")]
    [TestCase("insert into ConstraintCustomer values (2, 'ada@example.com', 2, 30)", 2627, typeof(DuplicateKeyException), Description = "unique constraint")]
    public void ViolatedConstraint(string sql, int number, Type expected)
    {
        Assert.That(() => _adoTemplate.ExecuteNonQuery(CommandType.Text, sql),
            Throws.TypeOf(expected).With.InnerException.Property("Number").EqualTo(number));
    }
}
