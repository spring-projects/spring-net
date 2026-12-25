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

using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework.AutoProxy;

/// <summary>
/// At the end of a container, a proxy stands in for the object that got the call at the start.
/// </summary>
[TestFixture]
public class ProxyLifecycleTests
{
    [Test]
    public void MethodsWithAttributesAreCalledOnce([Values] bool inner)
    {
        Worker.Calls.Clear();
        using (GenericApplicationContext context = new GenericApplicationContext())
        {
            context.RegisterObjectDefinition("processor", new RootObjectDefinition(typeof(InitDestroyAttributeObjectPostProcessor)));
            context.RegisterObjectDefinition("proxies", new RootObjectDefinition(typeof(ProxiesOfWorkers)));

            RootObjectDefinition worker = new RootObjectDefinition(typeof(Worker));
            RootObjectDefinition outer = new RootObjectDefinition(typeof(Outer));
            outer.PropertyValues.Add("Worker", inner ? worker : new Spring.Objects.Factory.Config.RuntimeObjectReference("worker"));
            if (!inner)
            {
                context.RegisterObjectDefinition("worker", worker);
            }

            context.RegisterObjectDefinition("outer", outer);
            context.Refresh();

            Assert.That(AopUtils.IsAopProxy(((Outer) context.GetObject("outer")).Worker), Is.True);
        }

        Assert.That(Worker.Calls, Is.EqualTo(new[] { "start", "end" }));
    }

    public class ProxiesOfWorkers : AbstractAutoProxyCreator
    {
        public ProxiesOfWorkers()
        {
            ProxyTargetType = true;
        }

        protected override IList<object> GetAdvicesAndAdvisorsForObject(Type targetType, string targetName, ITargetSource customTargetSource)
        {
            return typeof(Worker).IsAssignableFrom(targetType) ? new object[] { new PassOn() } : DO_NOT_PROXY;
        }
    }

    public class PassOn : IMethodInterceptor
    {
        public object Invoke(IMethodInvocation invocation) => invocation.Proceed();
    }

    public class Outer
    {
        public Worker Worker { get; set; }
    }

    public class Worker
    {
        public static List<string> Calls { get; } = new List<string>();

        [PostConstruct]
        public virtual void Start() => Calls.Add("start");

        [PreDestroy]
        public virtual void End() => Calls.Add("end");
    }
}
