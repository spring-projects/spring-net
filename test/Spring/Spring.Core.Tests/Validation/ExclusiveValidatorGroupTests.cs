/*
 * Copyright 2004 the original author or authors.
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

using NUnit.Framework;
using Spring.Expressions;
using Spring.Validation.Actions;

namespace Spring.Validation;

/// <summary>
/// Unit tests for the ExclusiveValidatorGroup class.
/// </summary>
/// <author>Aleksandar Seovic</author>
[TestFixture]
public sealed class ExclusiveValidatorGroupTests
{
    [Test]
    public void DefaultsToFastValidate()
    {
        ExclusiveValidatorGroup evg = new ExclusiveValidatorGroup();
        Assert.That(evg.FastValidate, Is.True);
    }

    [Test]
    public void WhenAllValidatorsReturnFalse()
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup();
        vg.Actions.Add(new ErrorMessageAction("exclusiveError", "exclusiveErrors"));

        vg.Validators.Add(new FalseValidator());
        vg.Validators.Add(new FalseValidator());
        vg.Validators.Add(new FalseValidator());

        IValidationErrors errors = new ValidationErrors();
        errors.AddError("existingErrors", new ErrorMessage("error", null));

        bool valid = vg.Validate(new object(), errors);

        Assert.That(valid, Is.False, "Validation should fail when all inner validators return false.");
        Assert.That(errors.GetErrors("errors").Count, Is.EqualTo(3));
        Assert.That(errors.GetErrors("exclusiveErrors").Count, Is.EqualTo(1));
        Assert.That(errors.GetErrors("existingErrors").Count, Is.EqualTo(1));
    }

    [Test]
    public void WhenAllValidatorsReturnTrue()
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup("true");
        vg.Actions.Add(new ErrorMessageAction("exclusiveError", "exclusiveErrors"));

        vg.Validators.Add(new TrueValidator());
        vg.Validators.Add(new TrueValidator());
        vg.Validators.Add(new TrueValidator());

        IValidationErrors errors = new ValidationErrors();
        errors.AddError("existingErrors", new ErrorMessage("error", null));

        bool valid = vg.Validate(new object(), errors);

        Assert.That(valid, Is.False, "Validation should fail when all inner validators return true.");
        Assert.That(errors.GetErrors("errors").Count, Is.EqualTo(0));
        Assert.That(errors.GetErrors("exclusiveErrors").Count, Is.EqualTo(1));
        Assert.That(errors.GetErrors("existingErrors").Count, Is.EqualTo(1));
    }

    [Test]
    public void WhenSingleValidatorReturnsTrue()
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup(Expression.Parse("true"));
        vg.Actions.Add(new ErrorMessageAction("exclusiveError", "exclusiveErrors"));

        vg.Validators.Add(new FalseValidator());
        vg.Validators.Add(new TrueValidator());
        vg.Validators.Add(new FalseValidator());

        IValidationErrors errors = new ValidationErrors();
        errors.AddError("existingErrors", new ErrorMessage("error", null));

        bool valid = vg.Validate(new object(), errors);

        Assert.That(valid, Is.True, "Validation should succeed when single inner validator returns true.");
        Assert.That(errors.GetErrors("errors").Count, Is.EqualTo(0));
        Assert.That(errors.GetErrors("exclusiveErrors").Count, Is.EqualTo(0));
        Assert.That(errors.GetErrors("existingErrors").Count, Is.EqualTo(1));

        // ALL validators are called
        Assert.That(((BaseTestValidator) vg.Validators[0]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[1]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[2]).WasCalled, Is.True);
    }

    [Test]
    public void WhenMultipleValidatorsReturnTrueAndFastValidate()
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup(Expression.Parse("true"));
        vg.FastValidate = true;
        IValidationErrors errors = new ValidationErrors();
        WhenMultipleValidatorsReturnTrue(vg, errors);
        // validators are called only until validation result is known
        Assert.That(errors.GetErrors("errors").Count, Is.EqualTo(1));
        Assert.That(((BaseTestValidator) vg.Validators[0]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[1]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[2]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[3]).WasCalled, Is.False);
    }

    [Test]
    public void WhenMultipleValidatorsReturnTrueAndNotFastValidate()
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup(Expression.Parse("true"));
        vg.FastValidate = false;
        IValidationErrors errors = new ValidationErrors();
        WhenMultipleValidatorsReturnTrue(vg, errors);
        // ALL validators are called
        Assert.That(errors.GetErrors("errors").Count, Is.EqualTo(2));
        Assert.That(((BaseTestValidator) vg.Validators[0]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[1]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[2]).WasCalled, Is.True);
        Assert.That(((BaseTestValidator) vg.Validators[3]).WasCalled, Is.True);
    }

    private void WhenMultipleValidatorsReturnTrue(ExclusiveValidatorGroup vg, IValidationErrors errors)
    {
        vg.Actions.Add(new ErrorMessageAction("exclusiveError", "exclusiveErrors"));

        vg.Validators.Add(new FalseValidator());
        vg.Validators.Add(new TrueValidator());
        vg.Validators.Add(new TrueValidator());
        vg.Validators.Add(new FalseValidator());

        errors.AddError("existingErrors", new ErrorMessage("error", null));

        bool valid = vg.Validate(new object(), errors);

        Assert.That(valid, Is.False, "Validation should not succeed when multiple inner validators return true.");
        Assert.That(errors.GetErrors("exclusiveErrors").Count, Is.EqualTo(1));
        Assert.That(errors.GetErrors("existingErrors").Count, Is.EqualTo(1));
    }

    [Test]
    public void ExactlyOneValidatorMayReturnTrue([Values(1, 2, 3, 4, 5)] int count, [Values] bool fastValidate)
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup { FastValidate = fastValidate };
        vg.Actions.Add(new ErrorMessageAction("exclusiveError", "exclusiveErrors"));
        for (int i = 0; i < count; i++)
        {
            vg.Validators.Add(new TrueValidator());
        }

        IValidationErrors errors = new ValidationErrors();
        bool valid = vg.Validate(new object(), errors);

        Assert.That(valid, Is.EqualTo(count == 1));
        Assert.That(errors.GetErrors("exclusiveErrors").Count, Is.EqualTo(count == 1 ? 0 : 1));
        Assert.That(vg.Validators.Cast<BaseTestValidator>().Count(x => x.WasCalled), Is.EqualTo(fastValidate ? Math.Min(count, 2) : count));
    }

    [Test]
    public void WhenGroupIsNotValidatedBecauseWhenExpressionReturnsFalse()
    {
        ExclusiveValidatorGroup vg = new ExclusiveValidatorGroup("false");
        vg.Validators.Add(new FalseValidator());
        vg.Validators.Add(new FalseValidator());

        IValidationErrors errors = new ValidationErrors();
        errors.AddError("existingErrors", new ErrorMessage("error", null));

        bool valid = vg.Validate(new object(), errors);

        Assert.That(valid, Is.True, "Validation should succeed when group validator is not evaluated.");
        Assert.That(errors.GetErrors("errors").Count, Is.EqualTo(0));
        Assert.That(errors.GetErrors("existingErrors").Count, Is.EqualTo(1));
    }
}
