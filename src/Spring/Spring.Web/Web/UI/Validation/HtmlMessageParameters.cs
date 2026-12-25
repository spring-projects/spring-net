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

using System.Web;
using Spring.Context;
using Spring.Context.Support;
using Spring.Validation;

namespace Spring.Web.UI.Validation;

/// <summary>
/// Encodes the parameters of an <see cref="ErrorMessage"/> for a message whose text is HTML.
/// </summary>
/// <remarks>
/// A parameter is plain text. Only an <see cref="IHtmlString"/> is HTML, and stays as it is.
/// </remarks>
internal static class HtmlMessageParameters
{
    public static object[] Encode(object[] parameters)
    {
        return parameters == null ? null : Array.ConvertAll(parameters, Encode);
    }

    private static object Encode(object parameter)
    {
        switch (parameter)
        {
            case null:
                return null;
            case string _:
            case char _:
            case IHtmlString _:
                return HttpUtility.HtmlEncode(parameter);
            case IMessageSourceResolvable resolvable:
                // Its text comes from the message source, like the one of the message.
                return new DefaultMessageSourceResolvable(resolvable.GetCodes(), Encode(resolvable.GetArguments()), resolvable.DefaultMessage);
        }

        // A number, a date or an enum has nothing to encode, and a message source may depend on its type.
        return Type.GetTypeCode(parameter.GetType()) == TypeCode.Object ? new EncodedObject(parameter) : parameter;
    }

    /// <summary>
    /// Encodes the text of an object when the message is formatted, because only then its format is known.
    /// </summary>
    private sealed class EncodedObject : IFormattable
    {
        private readonly object _value;

        public EncodedObject(object value)
        {
            _value = value;
        }

        public override string ToString()
        {
            return HttpUtility.HtmlEncode(_value.ToString());
        }

        public string ToString(string format, IFormatProvider formatProvider)
        {
            return _value is IFormattable formattable
                ? HttpUtility.HtmlEncode(formattable.ToString(format, formatProvider))
                : ToString();
        }
    }
}
