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

using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace Spring.Expressions;

/// <summary>
/// Represents logical MATCHES operator.
/// </summary>
/// <author>Aleksandar Seovic</author>
[Serializable]
public class OpMatches : BinaryOperator
{
    // The first pattern, compiled. It is the only one if the pattern is a string literal.
    private volatile Regex _regex;
    private bool _isConstant;

    /// <summary>
    /// Create a new instance
    /// </summary>
    public OpMatches() : base()
    {
    }

    /// <summary>
    /// Create a new instance from SerializationInfo
    /// </summary>
#if NET
    [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
#endif
    protected OpMatches(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
    }

    /// <summary>
    /// Returns a value for the logical MATCHES operator node.
    /// </summary>
    /// <param name="context">Context to evaluate expressions against.</param>
    /// <param name="evalContext">Current expression evaluation context.</param>
    /// <returns>
    /// true if the left operand matches the right operand, false otherwise.
    /// </returns>
    protected override object Get(object context, EvaluationContext evalContext)
    {
        string text = GetLeftValue(context, evalContext) as string;

        Regex regex = _regex;
        if (regex != null && _isConstant)
        {
            return regex.IsMatch(text);
        }

        string pattern = GetRightValue(context, evalContext) as string;
        if (regex == null)
        {
            regex = new Regex(pattern, RegexOptions.Compiled);
            _isConstant = IsStringLiteral(Right);
            _regex = regex; // last, for the other threads
        }

        // Compiling takes milliseconds. That pays off for a pattern that stays, but not for one that keeps changing:
        // the static method has a cache for those.
        return regex.ToString() == pattern ? regex.IsMatch(text) : Regex.IsMatch(text, pattern);
    }

    private static bool IsStringLiteral(SpringAST node)
    {
        // The parser puts each operand into an expression, and parentheses add another one.
        while (node is Expression && node.getNumberOfChildren() == 1)
        {
            node = node.getFirstChild();
        }

        return node is StringLiteralNode;
    }
}
