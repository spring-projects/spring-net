using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Spring.Collections;
using Spring.Core.IO;
using Spring.Expressions;
using Spring.Objects;
using Spring.Objects.Factory.Xml;
using Spring.Validation.Actions;

namespace Spring.Validation;

/// <summary>
/// Unit tests for the CollectionValidator class.
/// </summary>
/// <author>Damjan Tomic</author>
[TestFixture]
public class CollectionValidatorTests
{
    [Test]
    public void DefaultsToFastValidateIsFalse()
    {
        CollectionValidator cg = new CollectionValidator();
        Assert.That(cg.FastValidate, Is.False);
    }

    [Test]
    public void TestCollection()
    {
        IList persons = new ArrayList();

        persons.Add(new TestObject("Damjan Tomic", 24));
        persons.Add(new TestObject("Goran Milosavljevic", 24));
        persons.Add(new TestObject("Ivan Cikic", 28));

        RequiredValidator req = new RequiredValidator("Name", "true");

        RegularExpressionValidator reg = new RegularExpressionValidator("Name", "true", @"[a-z]*\s[a-z]*");
        reg.Options = RegexOptions.IgnoreCase;

        CollectionValidator validator = new CollectionValidator();
        validator.Validators.Add(req);
        validator.Validators.Add(reg);

        Assert.That(validator.Validate(persons, new ValidationErrors()), Is.True);
    }

    [Test]
    public void TestDifferentCollectionTypes()
    {
        const string xml = @"<?xml version='1.0' encoding='UTF-8' ?>
            <objects xmlns='http://www.springframework.net' xmlns:v='http://www.springframework.net/validation'>
          <v:group id='validatePerson' when='T(Spring.Objects.TestObject) == #this.GetType()'>
            <v:required id ='req' when='true' test='Name'/>
            <v:regex id ='reg' test='Name'>
              <v:property name='Expression' value='[a-z]*\s[a-z]*'/>
              <v:property name='Options' value='IgnoreCase'/>
              <v:message id='reg1' providers='regularni' when='true'>
                 <v:param value='#this.ToString()'/> 
              </v:message>
            </v:regex>
          </v:group>  
           <v:collection id='collectionValidator' validate-all='true'>
                <v:ref name='validatePerson'/>
           </v:collection>
           </objects>";

        MemoryStream stream = new MemoryStream(new UTF8Encoding().GetBytes(xml));
        IResource resource = new InputStreamResource(stream, "collectionValidator");

        XmlObjectFactory objectFactory = new XmlObjectFactory(resource, null);
        CollectionValidator validator = (CollectionValidator) objectFactory.GetObject("collectionValidator");

        IList listPersons = new ArrayList();
        IDictionary dictPersons = new Hashtable();
        ISet setPersons = new ListSet();

        listPersons.Add(new TestObject("DAMJAN Tomic", 24));
        listPersons.Add(new TestObject("Goran Milosavljevic", 24));
        listPersons.Add(new TestObject("Ivan CIKIC", 28));

        dictPersons.Add(1, listPersons[0]);
        dictPersons.Add(2, listPersons[1]);
        dictPersons.Add(3, listPersons[2]);

        setPersons.AddAll(listPersons);
        IValidationErrors ve = new ValidationErrors();

        Assert.That(validator.Validate(listPersons, ve), Is.True);
        Assert.That(ve.IsEmpty, Is.True);
        Assert.That(validator.Validate(dictPersons, ve), Is.True);
        Assert.That(ve.IsEmpty, Is.True);
        Assert.That(validator.Validate(setPersons, ve), Is.True);
        Assert.That(ve.IsEmpty, Is.True);
    }

    [Test]
    public void TestWithWrongArgumentType()
    {
        RequiredValidator req = new RequiredValidator("Name", "true");
        CollectionValidator validator = new CollectionValidator();
        validator.Validators.Add(req);

        TestObject tObj = new TestObject("Damjan Tomic", 24);

        //This should cause the ArgumentException because tObj is not a Collection
        Assert.Throws<ArgumentException>(() => validator.Validate(tObj, new ValidationErrors()));
    }

    [Test]
    public void TestValidationErrorsAreCollected()
    {
        IList persons = new ArrayList();

        persons.Add(new TestObject(null, 24));
        persons.Add(new TestObject("Goran Milosavljevic", 24));
        persons.Add(new TestObject("Ivan Cikic", 28));
        persons.Add(new TestObject(null, 20));

        RequiredValidator req = new RequiredValidator("Name", "true");
        req.Actions.Add(new ErrorMessageAction("1", new string[] { "firstProvider", "secondProvider" }));

        CollectionValidator validator = new CollectionValidator(true, true);

        validator.Validators.Add(req);

        IValidationErrors ve = new ValidationErrors();

        Assert.That(validator.Validate(persons, ve), Is.False);
        Assert.That(ve.IsEmpty, Is.False);
    }

    [TestCase(true, 2)]
    [TestCase(false, 1)]
    public void ConstructorHonoursValidateAll(bool validateAll, int expectedErrors)
    {
        AssertHonoursValidateAll(new CollectionValidator(validateAll, true), validateAll, expectedErrors);
    }

    [TestCase(true, 2)]
    [TestCase(false, 1)]
    public void ConstructorWithWhenStringHonoursValidateAll(bool validateAll, int expectedErrors)
    {
        AssertHonoursValidateAll(new CollectionValidator("true", validateAll, true), validateAll, expectedErrors);
    }

    [TestCase(true, 2)]
    [TestCase(false, 1)]
    public void ConstructorWithWhenExpressionHonoursValidateAll(bool validateAll, int expectedErrors)
    {
        AssertHonoursValidateAll(new CollectionValidator(Expression.Parse("true"), validateAll, true), validateAll, expectedErrors);
    }

    private static void AssertHonoursValidateAll(CollectionValidator validator, bool validateAll, int expectedErrors)
    {
        RequiredValidator req = new RequiredValidator("Name", "true");
        req.Actions.Add(new ErrorMessageAction("nameRequired", "errors"));
        validator.Validators.Add(req);

        IList persons = new ArrayList();
        persons.Add(new TestObject(null, 24));
        persons.Add(new TestObject("Goran Milosavljevic", 24));
        persons.Add(new TestObject(null, 20));

        IValidationErrors errors = new ValidationErrors();

        Assert.That(validator.ValidateAll, Is.EqualTo(validateAll));
        Assert.That(validator.Validate(persons, errors), Is.False);
        Assert.That(errors.GetErrors("errors"), Has.Count.EqualTo(expectedErrors));
    }

    [TestCase("", true)]
    [TestCase("fast-validate='false'", false)]
    [TestCase("fast-validate='true'", true)]
    [TestCase("validate-all='false'", true)]
    [TestCase("validate-all='true'", false)]
    [TestCase("fast-validate='true' validate-all='false'", true)]
    [TestCase("fast-validate='false' validate-all='true'", false)]
    [TestCase("fast-validate='false' validate-all='false'", true, Description = "validate-all wins")]
    [TestCase("fast-validate='true' validate-all='true'", false, Description = "validate-all wins")]
    public void FastValidateFromXmlAttributes(string attributes, bool expectedFastValidate)
    {
        string xml = $@"<?xml version='1.0' encoding='UTF-8' ?>
            <objects xmlns='http://www.springframework.net' xmlns:v='http://www.springframework.net/validation'>
              <v:collection id='collectionValidator' {attributes}>
                <v:required test='Name'/>
              </v:collection>
            </objects>";

        MemoryStream stream = new MemoryStream(new UTF8Encoding().GetBytes(xml));
        XmlObjectFactory objectFactory = new XmlObjectFactory(new InputStreamResource(stream, "collectionValidator"), null);
        CollectionValidator validator = (CollectionValidator) objectFactory.GetObject("collectionValidator");

        Assert.That(validator.FastValidate, Is.EqualTo(expectedFastValidate));
    }

    [Test]
    public void TestWithNull()
    {
        CollectionValidator validator = new CollectionValidator();
        //This should cause the ArgumentException because we passed null into Validate method
        Assert.Throws<ArgumentException>(() => validator.Validate(null, new ValidationErrors()));
    }

    [Test]
    public void TestNestingCollectionValidator()
    {
        Society soc = new Society();
        soc.Members.Add(new Inventor("Nikola Tesla", new DateTime(1856, 7, 9), "Serbian"));
        soc.Members.Add(new Inventor("Mihajlo Pupin", new DateTime(1854, 10, 9), "Serbian"));

        RequiredValidator req = new RequiredValidator("Name", "true");

        RegularExpressionValidator reg = new RegularExpressionValidator("Name", "true", @"[a-z]*\s[a-z]*");
        reg.Options = RegexOptions.IgnoreCase;

        CollectionValidator validator = new CollectionValidator();
        validator.Validators.Add(req);
        validator.Validators.Add(reg);

        validator.Context = Expression.Parse("Members");

        Assert.That(validator.Validate(soc, new ValidationErrors()), Is.True);

        validator.Context = null;
        Assert.That(validator.Validate(soc.Members, new ValidationErrors()), Is.True);
    }

    [Test]
    public void TestNestingCollectionValidatorWithXMLDescription()
    {
        const string xml = @"<?xml version='1.0' encoding='UTF-8' ?>
            <objects xmlns='http://www.springframework.net' xmlns:v='http://www.springframework.net/validation'>
              <v:group id='validatePerson' when='T(Spring.Objects.TestObject) == #this.GetType()'>
                <v:required id ='req' when='true' test='Name'/>
                <v:regex id ='reg' test='Name'>
                  <v:property name='Expression' value='[a-z]*\s[a-z]*'/>
                  <v:property name='Options' value='IgnoreCase'/>
                  <v:message id='reg1' providers='regExpr' when='true'>
                     <v:param value='#this.ToString()'/> 
                  </v:message>
                </v:regex>
              </v:group>  
           
              <v:group id='validator'>
                  <v:collection id='collectionValidator' validate-all='true' context='Members' include-element-errors='true'>
                      <v:message id='coll1' providers='membersCollection' when='true'>
                          <v:param value='#this.ToString()'/> 
                      </v:message>
                      <v:ref name='validatePerson'/>
                  </v:collection>     
              </v:group>  
           </objects>";

        MemoryStream stream = new MemoryStream(new UTF8Encoding().GetBytes(xml));
        IResource resource = new InputStreamResource(stream, "collection validator test");

        XmlObjectFactory objectFactory = new XmlObjectFactory(resource, null);

        ValidatorGroup validator = (ValidatorGroup) objectFactory.GetObject("validator");
        Society soc = new Society();

        soc.Members.Add(new TestObject("Damjan Tomic", 24));
        soc.Members.Add(new TestObject("Goran Milosavljevic", 24));
        soc.Members.Add(new TestObject("Ivan Cikic", 28));

        IValidationErrors err1 = new ValidationErrors();

        Assert.That(validator.Validate(soc, err1), Is.True);

        soc.Members.Add(new TestObject("foo", 30));
        soc.Members.Add(new TestObject("bar", 30));
        Assert.That(validator.Validate(soc, err1), Is.False);
    }
}
