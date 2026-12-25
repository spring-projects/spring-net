---
title: "Exception Translation"
description: "How provider errors become data access exceptions."
---

<div id="ado-exception-translation"></div>

AdoTemplate's methods throw exceptions within a Data Access Object (DAO) exception hierarchy described in [DAO support](../dao-support.md). In addition, the command text and error code of the exception are extracted and logged. This leads to easier to write provider independent exception handling layer since the exceptions thrown are not tied to a specific persistence technology. Additionally, for ADO.NET code the error messages logged provide information on the SQL and error code to better help diagnose the issue.
