/*
 * Copyright � 2002-2011 the original author or authors.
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

using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using Spring.Core.TypeResolution;
using Spring.Util;
using Spring.Reflection.Dynamic;

namespace Spring.Expressions;

/// <summary>
/// Represents parsed method node in the navigation expression.
/// </summary>
/// <author>Aleksandar Seovic</author>
[Serializable]
public class ConstructorNode : NodeWithArguments
{
    private ResolvedConstructor _resolvedConstructor;

    /// <summary>
    /// Create a new instance
    /// </summary>
    public ConstructorNode()
    {
    }

    /// <summary>
    /// Create a new instance
    /// </summary>
    public ConstructorNode(Type type)
        : base(type.FullName)
    {
    }

    /// <summary>
    /// Create a new instance from SerializationInfo
    /// </summary>
#if NET
    [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
#endif
    protected ConstructorNode(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
    }

    /// <summary>
    /// Creates new instance of the type defined by this node.
    /// </summary>
    /// <param name="context">Context to evaluate expressions against.</param>
    /// <param name="evalContext">Current expression evaluation context.</param>
    /// <returns>Node's value.</returns>
    protected override object Get(object context, EvaluationContext evalContext)
    {
        object[] argValues = ResolveArguments(evalContext);
        IDictionary namedArgValues = ResolveNamedArguments(evalContext);

        // read once: another thread can resolve for its own argument types in the meantime
        ResolvedConstructor resolved = _resolvedConstructor;
        if (resolved == null || !resolved.Arguments.Fits(argValues))
        {
            lock (this)
            {
                resolved = _resolvedConstructor;
                if (resolved == null || !resolved.Arguments.Fits(argValues))
                {
                    resolved = _resolvedConstructor = Resolve(argValues, namedArgValues, resolved);
                }
            }
        }

        object[] paramValues = resolved.ParamArrayType != null
            ? ReflectionUtils.PackageParamArray(argValues, resolved.Parameters.Length, resolved.ParamArrayType)
            : argValues;
        object instance = resolved.Constructor.Invoke(paramValues);
        if (namedArgValues != null)
        {
            SetNamedArguments(instance, namedArgValues, resolved.NamedArguments);
        }

        return instance;
    }

    /// <summary>
    /// Determines the type of object that should be instantiated.
    /// </summary>
    /// <param name="typeName">
    /// The type name to resolve.
    /// </param>
    /// <returns>
    /// The type of object that should be instantiated.
    /// </returns>
    /// <exception cref="TypeLoadException">
    /// If the type cannot be resolved.
    /// </exception>
    protected virtual Type GetObjectType(string typeName)
    {
        return TypeResolutionUtils.ResolveType(typeName);
    }

    /// <summary>
    /// Finds the constructor for the arguments of this call.
    /// </summary>
    /// <param name="argValues">Constructor argument values.</param>
    /// <param name="namedArgValues">Argument (property) name to value mappings.</param>
    /// <param name="previous">What was resolved for earlier argument types, or <c>null</c>.</param>
    /// <returns>
    /// The constructor for these argument types. When there is none, or more than one, this is
    /// <paramref name="previous"/> if that can take the arguments, which then stays what it was resolved for.
    /// </returns>
    private ResolvedConstructor Resolve(object[] argValues, IDictionary namedArgValues, ResolvedConstructor previous)
    {
        // the type and the named arguments don't depend on the argument types
        Type objectType = previous?.ObjectType ?? GetObjectType(this.getText().Trim());

        // A call that the lookup can't serve still uses the constructor of the call before, which converts a number
        // to the type of its parameter, for example. Threads that share the node decide which one that is, but only
        // for calls that would throw otherwise.
        ConstructorInfo ci;
        try
        {
            ci = GetBestConstructor(objectType, argValues);
        }
        catch (AmbiguousMatchException) when (previous?.CanTake(argValues) == true)
        {
            return previous;
        }

        if (ci == null)
        {
            if (previous?.CanTake(argValues) == true)
            {
                return previous;
            }

            throw new ArgumentException(
                String.Format("Constructor for the type [{0}] with a specified " +
                              "number and types of arguments does not exist.",
                    objectType.FullName));
        }

        ParameterInfo[] parameters = ci.GetParameters();
        Type paramArrayType = null;
        if (parameters.Length > 0)
        {
            ParameterInfo lastParameter = parameters[parameters.Length - 1];
            if (lastParameter.GetCustomAttributes(typeof(ParamArrayAttribute), false).Length > 0)
            {
                paramArrayType = lastParameter.ParameterType.GetElementType();
            }
        }

        // cache named args info
        IDictionary namedArguments = previous?.NamedArguments;
        if (namedArguments == null && namedArgValues != null)
        {
            namedArguments = new Hashtable(namedArgValues.Count);
            foreach (string name in namedArgValues.Keys)
            {
                namedArguments[name] = Expression.ParseProperty(name);
            }
        }

        return new ResolvedConstructor(
            objectType,
            new ArgumentSignature(argValues, parameters),
            new SafeConstructor(ci),
            paramArrayType,
            parameters,
            namedArguments);
    }

    /// <summary>
    /// Sets the named arguments (properties).
    /// </summary>
    /// <param name="instance">Instance to set property values on.</param>
    /// <param name="namedArgValues">Argument (property) name to value mappings.</param>
    /// <param name="namedArguments">Argument (property) name to parsed property mappings.</param>
    private static void SetNamedArguments(object instance, IDictionary namedArgValues, IDictionary namedArguments)
    {
        foreach (string name in namedArgValues.Keys)
        {
            IExpression property = (IExpression) namedArguments[name];
            property.SetValue(instance, namedArgValues[name]);
        }
    }

    private static ConstructorInfo GetBestConstructor(Type type, object[] argValues)
    {
        IList<ConstructorInfo> candidates = GetCandidateConstructors(type, argValues.Length);
        if (candidates.Count > 0)
        {
            return ReflectionUtils.GetConstructorByArgumentValues(candidates, argValues);
        }

        return null;
    }

    private static IList<ConstructorInfo> GetCandidateConstructors(Type type, int argCount)
    {
        ConstructorInfo[] ctors = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        List<ConstructorInfo> matches = new List<ConstructorInfo>();

        foreach (ConstructorInfo ctor in ctors)
        {
            ParameterInfo[] parameters = ctor.GetParameters();
            if (parameters.Length == argCount)
            {
                matches.Add(ctor);
            }
            else if (parameters.Length > 0)
            {
                ParameterInfo lastParameter = parameters[parameters.Length - 1];
                if (lastParameter.GetCustomAttributes(typeof(ParamArrayAttribute), false).Length > 0)
                {
                    matches.Add(ctor);
                }
            }
        }

        return matches;
    }

    // one object per resolution, so that a call never mixes the constructor of one with the types of another
    private sealed class ResolvedConstructor(
        Type objectType,
        ArgumentSignature arguments,
        SafeConstructor constructor,
        Type paramArrayType,
        ParameterInfo[] parameters,
        IDictionary namedArguments)
    {
        public readonly Type ObjectType = objectType;
        public readonly ArgumentSignature Arguments = arguments;
        public readonly SafeConstructor Constructor = constructor;
        public readonly Type ParamArrayType = paramArrayType;
        public readonly ParameterInfo[] Parameters = parameters;
        public readonly IDictionary NamedArguments = namedArguments;

        /// <summary>
        /// Whether the constructor can be called with arguments that it wasn't chosen for.
        /// </summary>
        public bool CanTake(object[] argValues)
        {
            if (ParamArrayType != null)
            {
                try
                {
                    argValues = ReflectionUtils.PackageParamArray(argValues, Parameters.Length, ParamArrayType);
                }
                catch (Exception e) when (e is InvalidCastException or ArgumentException)
                {
                    return false;
                }
            }

            return ArgumentSignature.CanPass(argValues, Parameters);
        }
    }
}
