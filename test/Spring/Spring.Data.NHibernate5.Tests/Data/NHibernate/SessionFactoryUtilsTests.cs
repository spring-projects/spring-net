/*
 * Copyright � 2002-2010 the original author or authors.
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

using System.Data.SqlClient;
using FakeItEasy;
using FirebirdSql.Data.FirebirdClient;
using NHibernate.Connection;
using NHibernate.Driver;
using NHibernate.Engine;
using Npgsql;
using NUnit.Framework;
using Spring.Context;
using Spring.Data.Common;
using Spring.Data.Support;
using Spring.Objects.Factory.Config;
using DbCommand = System.Data.Common.DbCommand;

namespace Spring.Data.NHibernate
{
    /// <summary>
    /// This class contains tests for SessionFactoryUtilsTest
    /// </summary>
    /// <author>Marko Lahma</author>
    [TestFixture]
    public class SessionFactoryUtilsTests
    {
        [Test]
        public void SessionFactoryUtilsWithGetDbProvider()
        {
            ISessionFactoryImplementor sessionFactory = SessionFactoryWithCommand(new SqlCommand());

            IDbProvider provider = SessionFactoryUtils.GetDbProvider(sessionFactory);

            Assert.That(provider.DbMetadata.CommandType, Is.EqualTo(typeof(SqlCommand)));
        }

        [Test]
        public void ErrorsOfCurrentDriverAreTranslatedByCode()
        {
            ISessionFactoryImplementor sessionFactory = SessionFactoryWithCommand(new NpgsqlCommand());

            Assert.That(SessionFactoryUtils.GetDbProvider(sessionFactory).DbMetadata.CommandType, Is.EqualTo(typeof(NpgsqlCommand)));
            Assert.That(SessionFactoryUtils.NewAdoExceptionTranslator(sessionFactory), Is.InstanceOf<ErrorCodeExceptionTranslator>());
        }

        [Test]
        public void OwnDescriptionOfDriverComesBeforeBuiltInOne()
        {
            ISessionFactoryImplementor sessionFactory = SessionFactoryWithCommand(new FbCommand());

            using (new AdditionalDbProviders("assembly://Spring.Data.Tests/Spring.Data.Common/OwnDriver.xml"))
            {
                Assert.That(SessionFactoryUtils.GetDbProvider(sessionFactory).DbMetadata.ProductName, Is.EqualTo("Own description"));
            }

            Assert.That(SessionFactoryUtils.GetDbProvider(sessionFactory).DbMetadata.ProductName, Is.EqualTo("Firebird Server"));
        }

        [Test]
        public void DescriptionOfExactVersionComesBeforeOneWithoutVersion()
        {
            ISessionFactoryImplementor sessionFactory = SessionFactoryWithCommand(new FbCommand());

            using (new AdditionalDbProviders("assembly://Spring.Data.Tests/Spring.Data.Common/OwnDriver.xml"))
            {
                IConfigurableApplicationContext context = (IConfigurableApplicationContext) DbProviderFactory.ApplicationContext;
                IObjectDefinition builtIn = context.ObjectFactory.GetObjectDefinition("Firebird");
                ObjectDefinitionHolder metadata = (ObjectDefinitionHolder) builtIn.ConstructorArgumentValues.GetNamedArgumentValue("dbMetaData").Value;
                metadata.ObjectDefinition.ConstructorArgumentValues.GetNamedArgumentValue("commandType").Value = typeof(FbCommand).AssemblyQualifiedName;

                Assert.That(SessionFactoryUtils.GetDbProvider(sessionFactory).DbMetadata.ProductName, Is.EqualTo("Firebird Server"));
            }
        }

        private static ISessionFactoryImplementor SessionFactoryWithCommand(DbCommand command)
        {
            ISessionFactoryImplementor sessionFactory = A.Fake<ISessionFactoryImplementor>();

            DriverBase driver = A.Fake<DriverBase>();
            A.CallTo(() => driver.CreateCommand()).Returns(command);

            IConnectionProvider cp = A.Fake<IConnectionProvider>();
            A.CallTo(() => cp.Driver).Returns(driver);

            A.CallTo(() => sessionFactory.ConnectionProvider).Returns(cp);

            return sessionFactory;
        }
    }
}
