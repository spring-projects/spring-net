---
title: "Spring user controls"
description: "The controls that come with Spring.Web."
---

<div id="web-usercontrols"></div>

Spring provides several custom user controls that are located in the `Spring.Web.UI.Controls` namespace. This section lists the controls and points to other documentation to provide additional information. Check the SDK docs for descriptions of controls that are not mentioned here.

## Validation controls {#web-validation-controls}

You can specify the location in the web page where validation errors are to be rendered by using the `ValidationSummary` and `ValidationError` controls. Two controls exist because they have different defaults for how errors are rendered. `ValidationSummary` is used to display potentially multiple errors identified by the validation framework. `ValidationError` is used to display field-level validation errors. Please refer to the section [ASP.NET usage tips](../validation.md#validation-aspnet-usage) in the chapter on the [Validation Framework](../validation.md) more information.

## Databinding controls

Some standard controls are not easy to use with Spring's databinding support. Examples are check boxes and ratio button groups. Here you should use the `CheckBoxList` and `RadioButtonGroup` controls. You can do databinding itself by using the [DataBindingPanel](data-binding.md#web-databindingpanel) instead of the using the BindingManager API within the code behind page.

## Calendar control

A pop-up DHTML calendar control is provided. It is a slightly modified version of the [Dynarch.com DHTML Calendar](https://web.archive.org/web/20080605031439/http://www.dynarch.com/projects/calendar) control written by Mihai Bazon.

## Panel control

You can suppress dependency injection for controls inside your ASP.NET by using the Panel control. See [Customizing control dependency injection](dependency-injection.md#web-controlling-di) .
