/*
 * Copyright © 2002-2026 the original author or authors.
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

using System.Reflection;
using Spring.Reflection.Dynamic;

namespace Spring.Expressions;

/// <summary>
/// The arguments a constructor or an indexer was chosen for, to tell whether it still fits those of
/// another call. It doesn't change once it is created.
/// </summary>
internal sealed class ArgumentSignature
{
    // the type of each argument, and null where the argument was null
    private readonly Type[] _types;

    private readonly bool[] _takesNull;

    public ArgumentSignature(object[] arguments, ParameterInfo[] parameters)
    {
        _types = new Type[arguments.Length];
        _takesNull = new bool[arguments.Length];

        bool isParamArray = parameters.Length > 0
                            && parameters[parameters.Length - 1].IsDefined(typeof(ParamArrayAttribute), false);

        for (int i = 0; i < arguments.Length; i++)
        {
            _types[i] = arguments[i]?.GetType();

            // whatever goes into a param array may be null
            if (isParamArray && i >= parameters.Length - 1)
            {
                _takesNull[i] = true;
            }
            else
            {
                Type parameterType = parameters[i].ParameterType;
                _takesNull[i] = !parameterType.IsValueType || Nullable.GetUnderlyingType(parameterType) != null;
            }
        }
    }

    /// <summary>
    /// Whether the arguments have the same types as before. A null has no type to choose by, so it
    /// fits wherever the parameter can take it.
    /// </summary>
    public bool Fits(object[] arguments)
    {
        if (arguments.Length != _types.Length)
        {
            return false;
        }

        for (int i = 0; i < arguments.Length; i++)
        {
            object argument = arguments[i];
            if (argument == null ? !_takesNull[i] : argument.GetType() != _types[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether a constructor or an indexer with these parameters can be called with the arguments,
    /// counting the conversions that the call itself makes.
    /// </summary>
    public static bool CanPass(object[] arguments, ParameterInfo[] parameters)
    {
        if (arguments.Length != parameters.Length)
        {
            return false;
        }

        for (int i = 0; i < arguments.Length; i++)
        {
            Type type = parameters[i].ParameterType;
            if (type.IsValueType)
            {
                // the generated code converts to a value type with this method
                try
                {
                    DynamicReflectionManager.ConvertValueTypeArgumentIfNecessary(arguments[i], type, i);
                }
                catch (InvalidCastException)
                {
                    return false;
                }
            }
            else if (arguments[i] != null && !type.IsInstanceOfType(arguments[i]))
            {
                return false;
            }
        }

        return true;
    }
}
