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

using System.Reflection.Emit;
using Spring.Context.Support;
using Spring.Proxy;

namespace Spring.Context.Attributes;

/// <summary>
/// Starts a container with configuration classes of a single fixture.
/// </summary>
/// <remarks>
/// Other fixtures scan this assembly and count what they find. The classes given here are therefore abstract,
/// which a scan leaves out, and each gets a class in memory that derives from it.
/// </remarks>
internal static class ConfigurationClassStarter
{
    public static CodeConfigApplicationContext Start(params Type[] abstractConfigurationClasses)
    {
        CodeConfigApplicationContext context = Create(abstractConfigurationClasses);
        context.Refresh();
        return context;
    }

    public static CodeConfigApplicationContext Create(params Type[] abstractConfigurationClasses)
    {
        var context = new CodeConfigApplicationContext();
        context.Register(Array.ConvertAll(abstractConfigurationClasses, MakeConcrete));
        return context;
    }

    private static Type MakeConcrete(Type type)
    {
        // In the module of the proxies, because .NET Framework allows no proxy for a class of another dynamic module.
        TypeBuilder builder = DynamicProxyManager.CreateTypeBuilder($"{type.Name}_{Guid.NewGuid():N}", type);
        return builder.CreateTypeInfo();
    }
}
