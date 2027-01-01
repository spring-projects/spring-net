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

using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using Spring.Expressions.Processors;
using Spring.Util;
using Spring.Reflection.Dynamic;

namespace Spring.Expressions;

/// <summary>
/// Represents parsed method node in the navigation expression.
/// </summary>
/// <author>Aleksandar Seovic</author>
[Serializable]
public class MethodNode : NodeWithArguments
{
    private const BindingFlags BINDING_FLAGS
        = BindingFlags.Public | BindingFlags.NonPublic
                              | BindingFlags.Instance | BindingFlags.Static
                              | BindingFlags.IgnoreCase;

    private static readonly IDictionary collectionProcessorMap = new Hashtable();
    private static readonly IDictionary extensionMethodProcessorMap = new Hashtable();

    private ResolvedMethod _resolvedMethod;

    /// <summary>
    /// Static constructor. Initializes a map of special collection processor methods.
    /// </summary>
    static MethodNode()
    {
        collectionProcessorMap.Add("count", new CountAggregator());
        collectionProcessorMap.Add("sum", new SumAggregator());
        collectionProcessorMap.Add("max", new MaxAggregator());
        collectionProcessorMap.Add("min", new MinAggregator());
        collectionProcessorMap.Add("average", new AverageAggregator());
        collectionProcessorMap.Add("sort", new SortProcessor());
        collectionProcessorMap.Add("orderBy", new OrderByProcessor());
        collectionProcessorMap.Add("distinct", new DistinctProcessor());
        collectionProcessorMap.Add("nonNull", new NonNullProcessor());
        collectionProcessorMap.Add("reverse", new ReverseProcessor());
        collectionProcessorMap.Add("convert", new ConversionProcessor());

        extensionMethodProcessorMap.Add("date", new DateConversionProcessor());
    }

    /// <summary>
    /// Create a new instance
    /// </summary>
    public MethodNode()
    {
    }

    /// <summary>
    /// Create a new instance from SerializationInfo
    /// </summary>
#if NET
    [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
#endif
    protected MethodNode(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
    }

    /// <summary>
    /// Returns node's value for the given context.
    /// </summary>
    /// <param name="context">Context to evaluate expressions against.</param>
    /// <param name="evalContext">Current expression evaluation context.</param>
    /// <returns>Node's value.</returns>
    protected override object Get(object context, EvaluationContext evalContext)
    {
        string methodName = this.getText();
        object[] argValues = ResolveArguments(evalContext);
        ICollectionProcessor localCollectionProcessor = null;
        IMethodCallProcessor methodCallProcessor = null;
        ResolvedMethod resolved;

        // resolve method, if necessary
        lock (this)
        {
            // check if it is a collection and the methodname denotes a collection processor
            if ((context == null || context is ICollection))
            {
                // predefined collection processor?
                localCollectionProcessor = (ICollectionProcessor) collectionProcessorMap[methodName];

                // user-defined collection processor?
                if (localCollectionProcessor == null && evalContext.Variables != null)
                {
                    object temp;
                    evalContext.Variables.TryGetValue(methodName, out temp);
                    localCollectionProcessor = temp as ICollectionProcessor;
                }
            }

            // try extension methods
            methodCallProcessor = (IMethodCallProcessor) extensionMethodProcessorMap[methodName];
            {
                // user-defined extension method processor?
                if (methodCallProcessor == null && evalContext.Variables != null)
                {
                    object temp;
                    evalContext.Variables.TryGetValue(methodName, out temp);
                    methodCallProcessor = temp as IMethodCallProcessor;
                }
            }

            // try instance method
            resolved = _resolvedMethod;
            if (context != null)
            {
                // calculate checksum, if the cached method matches the current context
                if (resolved == null || resolved.Hash != CalculateMethodHash(GetContextType(context), argValues))
                {
                    resolved = _resolvedMethod = Resolve(methodName, argValues, context);
                }
            }
        }

        // another thread can resolve the method anew from here on, so use only what 'resolved' holds

        if (localCollectionProcessor != null)
        {
            return localCollectionProcessor.Process((ICollection) context, argValues);
        }
        else if (methodCallProcessor != null)
        {
            return methodCallProcessor.Process(context, argValues);
        }
        else if (resolved?.Method != null)
        {
            object[] paramValues = (resolved.ParamArrayType != null)
                ? ReflectionUtils.PackageParamArray(argValues, resolved.ArgumentCount, resolved.ParamArrayType)
                : argValues;
            return resolved.Method.Invoke(context, paramValues);
        }
        else
        {
            // as a last resort, try a user-registered extension method; this is deliberately
            // consulted only when no CLR method matches, so an extension can never shadow a
            // real method
            ExpressionExtension extension = ExpressionExtensionRegistry.FindMethod(evalContext.Variables, context, methodName);
            if (extension != null)
            {
                object[] extensionArgs = new object[argValues.Length + 1];
                extensionArgs[0] = context;
                Array.Copy(argValues, 0, extensionArgs, 1, argValues.Length);

                extension.AssertArgumentCount(extensionArgs.Length);

                if (extension.LambdaExpression != null)
                {
                    return GetValueWithArguments(extension.LambdaExpression, context, evalContext, extensionArgs);
                }

                return extension.InvokeCallback(extensionArgs);
            }

            throw new ArgumentException(string.Format("Method '{0}' with the specified number and types of arguments does not exist.", methodName));
        }
    }

    private int CalculateMethodHash(Type contextType, object[] argValues)
    {
        HashCode hash = new HashCode();
        hash.Add(contextType.GetHashCode());

        for (int i = 0; i < argValues.Length; i++)
        {
            object arg = argValues[i];
            if (arg != null)
            {
                hash.Add(arg.GetType().GetHashCode());
            }
        }

        return hash.ToHashCode();
    }

    private static Type GetContextType(object context)
    {
        return context is Type ? (Type) context : context.GetType();
    }

    private ResolvedMethod Resolve(string methodName, object[] argValues, object context)
    {
        Type contextType = GetContextType(context);

        // check the context type first
        MethodInfo mi = GetBestMethod(contextType, methodName, BINDING_FLAGS, argValues);

        // if not found, probe the Type's type
        if (mi == null)
        {
            mi = GetBestMethod(typeof(Type), methodName, BINDING_FLAGS, argValues);
        }

        int hash = CalculateMethodHash(contextType, argValues);
        if (mi == null)
        {
            // remember the negative result so the reflection probe is not repeated for
            // the same context and argument types
            return new ResolvedMethod(hash, null, null, 0);
        }

        ParameterInfo[] parameters = mi.GetParameters();
        Type paramArrayType = null;
        if (parameters.Length > 0)
        {
            ParameterInfo lastParameter = parameters[parameters.Length - 1];
            if (lastParameter.GetCustomAttributes(typeof(ParamArrayAttribute), false).Length > 0)
            {
                paramArrayType = lastParameter.ParameterType.GetElementType();
            }
        }

        return new ResolvedMethod(hash, new SafeMethod(mi), paramArrayType, parameters.Length);
    }

    /// <summary>
    /// Gets the best method given the name, argument values, for a given type.
    /// </summary>
    /// <param name="type">The type on which to search for the method.</param>
    /// <param name="methodName">Name of the method.</param>
    /// <param name="bindingFlags">The binding flags.</param>
    /// <param name="argValues">The arg values.</param>
    /// <returns>Best matching method or null if none found.</returns>
    public static MethodInfo GetBestMethod(Type type, string methodName, BindingFlags bindingFlags, object[] argValues)
    {
        MethodInfo mi = null;
        try
        {
            mi = type.GetMethod(methodName, bindingFlags | BindingFlags.FlattenHierarchy);
        }
        catch (AmbiguousMatchException)
        {
            IList<MethodInfo> overloads = GetCandidateMethods(type, methodName, bindingFlags, argValues.Length);
            if (overloads.Count > 0)
            {
                mi = ReflectionUtils.GetMethodByArgumentValues(overloads, argValues);
            }
        }

        return mi;
    }

    private static IList<MethodInfo> GetCandidateMethods(Type type, string methodName, BindingFlags bindingFlags, int argCount)
    {
        MethodInfo[] methods = type.GetMethods(bindingFlags | BindingFlags.FlattenHierarchy);
        List<MethodInfo> matches = new List<MethodInfo>();

        foreach (MethodInfo method in methods)
        {
            if (method.Name == methodName)
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == argCount)
                {
                    matches.Add(method);
                }
                else if (parameters.Length > 0)
                {
                    ParameterInfo lastParameter = parameters[parameters.Length - 1];
                    if (lastParameter.GetCustomAttributes(typeof(ParamArrayAttribute), false).Length > 0)
                    {
                        matches.Add(method);
                    }
                }
            }
        }

        return matches;
    }

    /// <summary>
    /// The method found for a context type and argument types. It never changes, so that a
    /// thread which holds a reference to it cannot see the method of another thread.
    /// </summary>
    private sealed class ResolvedMethod(int hash, SafeMethod method, Type paramArrayType, int argumentCount)
    {
        public int Hash { get; } = hash;

        /// <summary><see langword="null"/> when there is no such method.</summary>
        public SafeMethod Method { get; } = method;

        /// <summary><see langword="null"/> when the method has no param array.</summary>
        public Type ParamArrayType { get; } = paramArrayType;

        public int ArgumentCount { get; } = argumentCount;
    }
}
