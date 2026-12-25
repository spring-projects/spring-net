---
title: "Approaches to Data Access"
description: "The two styles of data access: AdoTemplate and database operations as objects."
---

<div id="ado-data-access-approaches"></div>

Spring provides two styles to interact with ADO.NET. The first is a 'template' based approach in which you create an single instance of `AdoTemplate` to be used by all your DAO implementations. Your DAO methods are frequently implemented as a single method call on the template class as described in detail in the following section. The other approach a more object-oriented manner that models database operations as objects. For example, one can encapsulate the functionality of a database query via an `AdoQuery` class and a create/update/delete operation as a `AdoNonQuery` class. Stored procedures are also modelled in this manner via the class `StoredProcedure`. To use these classes you inherit from them and define the details of the operation in the constructor and implement an abstract method. This reads very cleanly when looking at DAO method implementation as you can generally see all the details of what is going on.

Generally speaking, experience has shown that the AdoTemplate approach reads very cleanly when looking at DAO method implementation as you can generally see all the details of what is going on as compared to the object based approach. The object based approach however, offers some advantages when calling stored procedures since it acts as a cache of derived stored procedure arguments and can be invoked passing a variable length argument list to the 'execute' method. As always, take a look at both approaches and use the approach that provides you with the most benefit for a particular situation.
