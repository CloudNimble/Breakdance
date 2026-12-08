// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Reflection;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Provides access to the non-public fields, properties, and methods of an object, so tests can reach members they could
    /// not otherwise call.
    /// </summary>
    /// <example>
    /// <code>
    /// var widget = new PrivateObject(new Widget());
    /// widget.SetField("_count", 3);
    /// var total = (int)widget.Invoke("CalculateTotal");
    /// </code>
    /// </example>
    /// <remarks>
    /// This type originally shipped in <c>Microsoft.VisualStudio.TestTools.UnitTesting</c> and was removed from MSTest V2.
    /// Use <see cref="PrivateType"/> for static members.
    /// </remarks>
    public class PrivateObject
    {

        #region Fields

        /// <summary>
        /// Specifies the binding flags that find public and non-public instance members.
        /// </summary>
        private const BindingFlags BindToEveryThing = BindingFlags.Default | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;

        /// <summary>
        /// Specifies the binding flags that find public and non-public instance constructors.
        /// </summary>
        private const BindingFlags ConstructorFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.CreateInstance | BindingFlags.NonPublic;

        /// <summary>
        /// Represents the generic methods of <see cref="originalType"/>, or <see langword="null"/> until they are first needed.
        /// </summary>
        private GenericMethodLookup genericMethods;

        /// <summary>
        /// Represents the type whose members are reached.
        /// </summary>
        private Type originalType;

        /// <summary>
        /// Represents the wrapped object.
        /// </summary>
        private object target;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the type whose members are reached.
        /// </summary>
        /// <value>
        /// The type of the wrapped object, or the type passed to the constructor as a <see cref="PrivateType"/>.
        /// </value>
        public Type RealType => originalType;

        /// <summary>
        /// Gets or sets the wrapped object.
        /// </summary>
        /// <value>
        /// The wrapped object. Setting it also sets <see cref="RealType"/> to the new object's type.
        /// </value>
        /// <exception cref="ArgumentNullException">The value being set is <see langword="null"/>.</exception>
        public object Target
        {
            get => target;

            set
            {
                Ensure.ArgumentNotNull(value, nameof(value));

                target = value;
                originalType = value.GetType();
                genericMethods = null;
            }
        }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps the specified object.
        /// </summary>
        /// <param name="obj">The object to wrap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="obj"/> is <see langword="null"/>.</exception>
        public PrivateObject(object obj)
        {
            Ensure.ArgumentNotNull(obj, nameof(obj));

            target = obj;
            originalType = obj.GetType();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps the specified object and reaches its
        /// members through the specified type.
        /// </summary>
        /// <param name="obj">The object to wrap.</param>
        /// <param name="type">The type whose members are reached, such as a base type that declares private members.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
        public PrivateObject(object obj, PrivateType type)
        {
            Ensure.ArgumentNotNull(type, nameof(type));

            target = obj;
            originalType = type.ReferencedType;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps the object reached by following a path
        /// of fields and properties from the specified object.
        /// </summary>
        /// <param name="obj">The object, or <see cref="PrivateObject"/>, that the path starts from.</param>
        /// <param name="memberToAccess">The field and property names to follow, separated by periods, such as <c>m_X.m_Y.m_Z</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="memberToAccess"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="memberToAccess"/> is empty, or one of its names is empty or contains white space.</exception>
        public PrivateObject(object obj, string memberToAccess)
        {
            Ensure.ArgumentNotNull(memberToAccess, nameof(memberToAccess));
            ValidateAccessString(memberToAccess);

            var current = obj as PrivateObject ?? new PrivateObject(obj);
            foreach (var member in memberToAccess.Split('.'))
            {
                var next = current.InvokeHelper(member, BindToEveryThing | BindingFlags.GetField | BindingFlags.GetProperty, null, CultureInfo.InvariantCulture);
                current = new PrivateObject(next);
            }

            target = current.target;
            originalType = current.originalType;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps a new instance of the type with the
        /// specified name, created with the constructor that matches the arguments.
        /// </summary>
        /// <param name="assemblyName">The name of the assembly that declares the type.</param>
        /// <param name="typeName">The full name of the type.</param>
        /// <param name="args">An array that contains the arguments to pass to the constructor.</param>
        public PrivateObject(string assemblyName, string typeName, params object[] args)
            : this(assemblyName, typeName, null, args)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps a new instance of the type with the
        /// specified name, created with the constructor that has the specified parameter types.
        /// </summary>
        /// <param name="assemblyName">The name of the assembly that declares the type.</param>
        /// <param name="typeName">The full name of the type.</param>
        /// <param name="parameterTypes">An array that contains the types of the constructor's parameters, in order, or <see langword="null"/> to match the constructor by its arguments.</param>
        /// <param name="args">An array that contains the arguments to pass to the constructor.</param>
        public PrivateObject(string assemblyName, string typeName, Type[] parameterTypes, object[] args)
            : this(Type.GetType($"{typeName}, {assemblyName}", false), parameterTypes, args)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps a new instance of the specified type,
        /// created with the constructor that matches the arguments.
        /// </summary>
        /// <param name="type">The type of the object to create.</param>
        /// <param name="args">An array that contains the arguments to pass to the constructor.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
        public PrivateObject(Type type, params object[] args)
            : this(type, null, args)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps a new instance of the specified type,
        /// created with the constructor that has the specified parameter types.
        /// </summary>
        /// <param name="type">The type of the object to create.</param>
        /// <param name="parameterTypes">An array that contains the types of the constructor's parameters, in order, or <see langword="null"/> to match the constructor by its arguments.</param>
        /// <param name="args">An array that contains the arguments to pass to the constructor.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">No constructor of <paramref name="type"/> has the parameter types in <paramref name="parameterTypes"/>.</exception>
        public PrivateObject(Type type, Type[] parameterTypes, object[] args)
        {
            Ensure.ArgumentNotNull(type, nameof(type));

            var constructor = parameterTypes is null
                ? null
                : type.GetConstructor(BindToEveryThing, null, parameterTypes, null)
                    ?? throw new ArgumentException("The constructor with the specified signature could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.");

            try
            {
                target = constructor is null ? Activator.CreateInstance(type, ConstructorFlags, null, args, null) : constructor.Invoke(args);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                throw e.InnerException;
            }

            originalType = target.GetType();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Determines whether the specified object is a <see cref="PrivateObject"/> that wraps an equal object.
        /// </summary>
        /// <param name="obj">The object to compare with the current instance.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="obj"/> is this instance or a <see cref="PrivateObject"/> whose wrapped object
        /// equals <see cref="Target"/>; otherwise, <see langword="false"/>.
        /// </returns>
        public override bool Equals(object obj)
        {
            if (ReferenceEquals(this, obj))
            {
                return true;
            }

            // Only the exact type is compared, so an instance of a derived type is never equal.
            return obj?.GetType() == typeof(PrivateObject) && target.Equals(((PrivateObject)obj).target);
        }

        /// <summary>
        /// Gets an element of an array held in a field or property of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        /// <returns>
        /// The element at the specified indices.
        /// </returns>
        public object GetArrayElement(string name, params int[] indices) => GetArrayElement(name, BindToEveryThing, indices);

        /// <summary>
        /// Gets an element of an array held in a field or property of the wrapped object, searched for with the specified binding
        /// flags.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        /// <returns>
        /// The element at the specified indices.
        /// </returns>
        public object GetArrayElement(string name, BindingFlags bindingFlags, params int[] indices)
        {
            var array = (Array)InvokeHelper(name, BindingFlags.GetField | BindingFlags.GetProperty | bindingFlags, null, CultureInfo.InvariantCulture);
            return array.GetValue(indices);
        }

        /// <summary>
        /// Gets the value of a field of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <returns>
        /// The value of the field.
        /// </returns>
        public object GetField(string name) => GetField(name, BindToEveryThing);

        /// <summary>
        /// Gets the value of a field of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <returns>
        /// The value of the field.
        /// </returns>
        public object GetField(string name, BindingFlags bindingFlags) =>
            InvokeHelper(name, BindingFlags.GetField | bindingFlags, null, CultureInfo.InvariantCulture);

        /// <summary>
        /// Gets the value of a field or property of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <returns>
        /// The value of the field or property.
        /// </returns>
        public object GetFieldOrProperty(string name) => GetFieldOrProperty(name, BindToEveryThing);

        /// <summary>
        /// Gets the value of a field or property of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <returns>
        /// The value of the field or property.
        /// </returns>
        public object GetFieldOrProperty(string name, BindingFlags bindingFlags) =>
            InvokeHelper(name, BindingFlags.GetField | BindingFlags.GetProperty | bindingFlags, null, CultureInfo.InvariantCulture);

        /// <summary>
        /// Returns the hash code of the wrapped object.
        /// </summary>
        /// <returns>
        /// The hash code of <see cref="Target"/>.
        /// </returns>
        public override int GetHashCode() => target.GetHashCode();

        /// <summary>
        /// Gets the value of a property or indexer of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, params object[] args) => GetProperty(name, null, args);

        /// <summary>
        /// Gets the value of the property or indexer of the wrapped object that has the specified parameter types.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, Type[] parameterTypes, object[] args) => GetProperty(name, BindToEveryThing, parameterTypes, args);

        /// <summary>
        /// Gets the value of a property or indexer of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, BindingFlags bindingFlags, params object[] args) => GetProperty(name, bindingFlags, null, args);

        /// <summary>
        /// Gets the value of the property or indexer of the wrapped object that has the specified parameter types, searched for
        /// with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args)
        {
            if (parameterTypes is null)
            {
                return InvokeHelper(name, bindingFlags | BindingFlags.GetProperty, args, null);
            }

            var property = originalType.GetProperty(name, bindingFlags, null, null, parameterTypes, null) ?? throw MemberNotFound(name);

            try
            {
                return property.GetValue(target, args);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                throw e.InnerException;
            }
        }

        /// <summary>
        /// Invokes a method of the wrapped object, selected by name and by the specified arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, params object[] args) => Invoke(name, null, args, CultureInfo.InvariantCulture);

        /// <summary>
        /// Invokes the method of the wrapped object that has the specified name and parameter types.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, Type[] parameterTypes, object[] args) => Invoke(name, parameterTypes, args, CultureInfo.InvariantCulture);

        /// <summary>
        /// Invokes the generic method of the wrapped object that has the specified name and parameter types, constructed with the
        /// specified type arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="typeArguments">An array that contains the type arguments of a generic method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, Type[] parameterTypes, object[] args, Type[] typeArguments) =>
            Invoke(name, BindToEveryThing, parameterTypes, args, CultureInfo.InvariantCulture, typeArguments);

        /// <summary>
        /// Invokes a method of the wrapped object, selected by name and by the specified arguments, converting the arguments with
        /// the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, object[] args, CultureInfo culture) => Invoke(name, null, args, culture);

        /// <summary>
        /// Invokes the method of the wrapped object that has the specified name and parameter types, converting the arguments
        /// with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, Type[] parameterTypes, object[] args, CultureInfo culture) =>
            Invoke(name, BindToEveryThing, parameterTypes, args, culture);

        /// <summary>
        /// Invokes a method of the wrapped object, searched for with the specified binding flags and selected by the specified
        /// arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, BindingFlags bindingFlags, params object[] args) =>
            Invoke(name, bindingFlags, null, args, CultureInfo.InvariantCulture);

        /// <summary>
        /// Invokes the method of the wrapped object that has the specified name and parameter types, searched for with the
        /// specified binding flags.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args) =>
            Invoke(name, bindingFlags, parameterTypes, args, CultureInfo.InvariantCulture);

        /// <summary>
        /// Invokes a method of the wrapped object, searched for with the specified binding flags and selected by the specified
        /// arguments, converting the arguments with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, BindingFlags bindingFlags, object[] args, CultureInfo culture) =>
            Invoke(name, bindingFlags, null, args, culture);

        /// <summary>
        /// Invokes the method of the wrapped object that has the specified name and parameter types, searched for with the
        /// specified binding flags, converting the arguments with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args, CultureInfo culture) =>
            Invoke(name, bindingFlags, parameterTypes, args, culture, null);

        /// <summary>
        /// Invokes the method of the wrapped object that has the specified name and parameter types, searched for with the
        /// specified binding flags and constructed with the specified type arguments when it is generic.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <param name="typeArguments">An array that contains the type arguments of a generic method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args, CultureInfo culture, Type[] typeArguments)
        {
            if (parameterTypes is null)
            {
                return InvokeHelper(name, bindingFlags | BindingFlags.InvokeMethod, args, culture);
            }

            bindingFlags |= BindToEveryThing | BindingFlags.Instance;

            var member = originalType.GetMethod(name, bindingFlags, null, parameterTypes, null);

            // Reflection does not find a method whose parameters use its type parameters, so with type arguments the generic
            // methods of the type are searched for one with the right signature.
            if (member is null && typeArguments is not null)
            {
                genericMethods ??= new GenericMethodLookup(originalType, BindToEveryThing);
                member = genericMethods.Find(name, parameterTypes, typeArguments, bindingFlags);
            }

            if (member is null)
            {
                throw MemberNotFound(name);
            }

            try
            {
                var method = member.IsGenericMethodDefinition ? member.MakeGenericMethod(typeArguments) : member;
                return method.Invoke(target, bindingFlags, null, args, culture);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                throw e.InnerException;
            }
        }

        /// <summary>
        /// Sets an element of an array held in a field or property of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        public void SetArrayElement(string name, object value, params int[] indices) => SetArrayElement(name, BindToEveryThing, value, indices);

        /// <summary>
        /// Sets an element of an array held in a field or property of the wrapped object, searched for with the specified binding
        /// flags.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        public void SetArrayElement(string name, BindingFlags bindingFlags, object value, params int[] indices)
        {
            var array = (Array)InvokeHelper(name, BindingFlags.GetField | BindingFlags.GetProperty | bindingFlags, null, CultureInfo.InvariantCulture);
            array.SetValue(value, indices);
        }

        /// <summary>
        /// Sets the value of a field of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="value">The value to set.</param>
        public void SetField(string name, object value) => SetField(name, BindToEveryThing, value);

        /// <summary>
        /// Sets the value of a field of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        public void SetField(string name, BindingFlags bindingFlags, object value) =>
            InvokeHelper(name, BindingFlags.SetField | bindingFlags, [value], CultureInfo.InvariantCulture);

        /// <summary>
        /// Sets the value of a field or property of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="value">The value to set.</param>
        public void SetFieldOrProperty(string name, object value) => SetFieldOrProperty(name, BindToEveryThing, value);

        /// <summary>
        /// Sets the value of a field or property of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        public void SetFieldOrProperty(string name, BindingFlags bindingFlags, object value) =>
            InvokeHelper(name, BindingFlags.SetField | BindingFlags.SetProperty | bindingFlags, [value], CultureInfo.InvariantCulture);

        /// <summary>
        /// Sets the value of a property or indexer of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, object value, params object[] args) => SetProperty(name, null, value, args);

        /// <summary>
        /// Sets the value of the property or indexer of the wrapped object that has the specified parameter types.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, Type[] parameterTypes, object value, object[] args) =>
            SetProperty(name, BindToEveryThing, value, parameterTypes, args);

        /// <summary>
        /// Sets the value of a property or indexer of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, BindingFlags bindingFlags, object value, params object[] args) =>
            SetProperty(name, bindingFlags, value, null, args);

        /// <summary>
        /// Sets the value of the property or indexer of the wrapped object that has the specified parameter types, searched for
        /// with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, BindingFlags bindingFlags, object value, Type[] parameterTypes, object[] args)
        {
            if (parameterTypes is null)
            {
                // Reflection takes the index values first and the value to set last.
                InvokeHelper(name, bindingFlags | BindingFlags.SetProperty, [.. args ?? [], value], null);
                return;
            }

            var property = originalType.GetProperty(name, bindingFlags, null, null, parameterTypes, null) ?? throw MemberNotFound(name);

            try
            {
                property.SetValue(target, value, args);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                throw e.InnerException;
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Creates the exception thrown when a member with the specified name and parameter types is not found.
        /// </summary>
        /// <param name="name">The name of the member that was searched for.</param>
        /// <returns>
        /// The exception to throw.
        /// </returns>
        internal static ArgumentException MemberNotFound(string name) =>
            new($"The member specified ({name}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.");

        /// <summary>
        /// Invokes a member of <see cref="RealType"/> on the wrapped object, rethrowing the exception the member throws instead
        /// of a <see cref="TargetInvocationException"/>.
        /// </summary>
        /// <param name="name">The name of the member.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for and what is done with it.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the member returns.
        /// </returns>
        private object InvokeHelper(string name, BindingFlags bindingFlags, object[] args, CultureInfo culture)
        {
            try
            {
                return originalType.InvokeMember(name, bindingFlags, null, target, args, culture);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                throw e.InnerException;
            }
        }

        /// <summary>
        /// Throws an exception when a path of member names is not valid.
        /// </summary>
        /// <param name="access">The member names, separated by periods.</param>
        /// <exception cref="ArgumentException"><paramref name="access"/> is empty, or one of its names is empty or contains white space.</exception>
        private static void ValidateAccessString(string access)
        {
            if (access.Length == 0)
            {
                throw new ArgumentException("Access string has invalid syntax.");
            }

            foreach (var member in access.Split('.'))
            {
                if (member.Length == 0 || member.IndexOfAny([' ', '\t', '\n']) != -1)
                {
                    throw new ArgumentException("Access string has invalid syntax.");
                }
            }
        }

        #endregion

    }

}
