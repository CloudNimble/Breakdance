// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        // bind everything
        private const BindingFlags BindToEveryThing = BindingFlags.Default | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;

        private static BindingFlags constructorFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.CreateInstance | BindingFlags.NonPublic;

        private object target;     // automatically initialized to null
        private Type originalType; // automatically initialized to null

        private Dictionary<string, LinkedList<MethodInfo>> methodCache; // automatically initialized to null

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps the object reached by following a path
        /// of fields and properties from the specified object.
        /// </summary>
        /// <param name="obj">The object, or <see cref="PrivateObject"/>, that the path starts from.</param>
        /// <param name="memberToAccess">The field and property names to follow, separated by periods, such as <c>m_X.m_Y.m_Z</c>.</param>
        /// <exception cref="ArgumentException"><paramref name="memberToAccess"/> is empty, or one of its names is empty or contains white space.</exception>
        public PrivateObject(object obj, string memberToAccess)
        {
#pragma warning disable CA1062 // Validate arguments of public methods
            ValidateAccessString(memberToAccess);
#pragma warning restore CA1062 // Validate arguments of public methods

            PrivateObject temp = obj as PrivateObject;
            temp ??= new PrivateObject(obj);

            // Split The access string
            var arr = memberToAccess.Split(new char[] { '.' });

            for (var i = 0; i < arr.Length; i++)
            {
                object next = temp.InvokeHelper(arr[i], BindToEveryThing | BindingFlags.Instance | BindingFlags.GetField | BindingFlags.GetProperty, null, CultureInfo.InvariantCulture);
                temp = new PrivateObject(next);
            }

            target = temp.target;
            originalType = temp.originalType;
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
            : this(Type.GetType(string.Format(CultureInfo.InvariantCulture, "{0}, {1}", typeName, assemblyName), false), parameterTypes, args)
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

            object o;
            if (parameterTypes != null)
            {
                ConstructorInfo ci = type.GetConstructor(BindToEveryThing, null, parameterTypes, null);
                if (ci == null)
                {
                    throw new ArgumentException("The constructor with the specified signature could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.");
                }

                try
                {
                    o = ci.Invoke(args);
                }
                catch (TargetInvocationException e)
                {
                    Debug.Assert(e.InnerException != null, "Inner exception should not be null.");
                    if (e.InnerException != null)
                    {
                        throw e.InnerException;
                    }

                    throw;
                }
            }
            else
            {
                o = Activator.CreateInstance(type, constructorFlags, null, args, null);
            }

            ConstructFrom(o);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateObject"/> class that wraps the specified object.
        /// </summary>
        /// <param name="obj">The object to wrap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="obj"/> is <see langword="null"/>.</exception>
        public PrivateObject(object obj)
        {
            Ensure.ArgumentNotNull(obj, nameof(obj));

            ConstructFrom(obj);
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
        /// Gets or sets the wrapped object.
        /// </summary>
        /// <value>
        /// The wrapped object. Setting it also sets <see cref="RealType"/> to the new object's type.
        /// </value>
        /// <exception cref="ArgumentNullException">The value being set is <see langword="null"/>.</exception>
        public object Target
        {
            get
            {
                return target;
            }

            set
            {
                Ensure.ArgumentNotNull(value, nameof(value));

                target = value;
                originalType = value.GetType();
            }
        }

        /// <summary>
        /// Gets the type whose members are reached.
        /// </summary>
        /// <value>
        /// The type of the wrapped object, or the type passed to the constructor as a <see cref="PrivateType"/>.
        /// </value>
        public Type RealType
        {
            get
            {
                return originalType;
            }
        }

        private Dictionary<string, LinkedList<MethodInfo>> GenericMethodCache
        {
            get
            {
                if (methodCache == null)
                {
                    BuildGenericMethodCacheForType(originalType);
                }

                Debug.Assert(methodCache != null, "Invalid method cache for type.");

                return methodCache;
            }
        }

        /// <summary>
        /// Returns the hash code of the wrapped object.
        /// </summary>
        /// <returns>
        /// The hash code of <see cref="Target"/>.
        /// </returns>
        public override int GetHashCode()
        {
            Debug.Assert(target != null, "target should not be null.");
            return target.GetHashCode();
        }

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
            if (this != obj)
            {
                Debug.Assert(target != null, "target should not be null.");
                if (typeof(PrivateObject) == obj?.GetType())
                {
                    return target.Equals(((PrivateObject)obj).target);
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Invokes a method of the wrapped object, selected by name and by the specified arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, params object[] args)
        {
            return Invoke(name, null, args, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invokes the method of the wrapped object that has the specified name and parameter types.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object Invoke(string name, Type[] parameterTypes, object[] args)
        {
            return Invoke(name, parameterTypes, args, CultureInfo.InvariantCulture);
        }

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
        public object Invoke(string name, Type[] parameterTypes, object[] args, Type[] typeArguments)
        {
            return Invoke(name, BindToEveryThing, parameterTypes, args, CultureInfo.InvariantCulture, typeArguments);
        }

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
        public object Invoke(string name, object[] args, CultureInfo culture)
        {
            return Invoke(name, null, args, culture);
        }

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
        public object Invoke(string name, Type[] parameterTypes, object[] args, CultureInfo culture)
        {
            return Invoke(name, BindToEveryThing, parameterTypes, args, culture);
        }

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
        public object Invoke(string name, BindingFlags bindingFlags, params object[] args)
        {
            return Invoke(name, bindingFlags, null, args, CultureInfo.InvariantCulture);
        }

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
        public object Invoke(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args)
        {
            return Invoke(name, bindingFlags, parameterTypes, args, CultureInfo.InvariantCulture);
        }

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
        public object Invoke(string name, BindingFlags bindingFlags, object[] args, CultureInfo culture)
        {
            return Invoke(name, bindingFlags, null, args, culture);
        }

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
        public object Invoke(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args, CultureInfo culture)
        {
            return Invoke(name, bindingFlags, parameterTypes, args, culture, null);
        }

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
            if (parameterTypes != null)
            {
                bindingFlags |= BindToEveryThing | BindingFlags.Instance;

                // Fix up the parameter types
                MethodInfo member = originalType.GetMethod(name, bindingFlags, null, parameterTypes, null);

                // If the method was not found and type arguments were provided for generic paramaters,
                // attempt to look up a generic method.
                if ((member == null) && (typeArguments != null))
                {
                    // This method may contain generic parameters...if so, the previous call to
                    // GetMethod() will fail because it doesn't fully support generic parameters.

                    // Look in the method cache to see if there is a generic method
                    // on the incoming type that contains the correct signature.
                    member = GetGenericMethodFromCache(name, parameterTypes, typeArguments, bindingFlags);
                }

                if (member == null)
                {
                    throw new ArgumentException(
                        string.Format(CultureInfo.CurrentCulture, "The member specified ({0}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.", name));
                }

                try
                {
                    if (member.IsGenericMethodDefinition)
                    {
                        MethodInfo constructed = member.MakeGenericMethod(typeArguments);
                        return constructed.Invoke(target, bindingFlags, null, args, culture);
                    }
                    else
                    {
                        return member.Invoke(target, bindingFlags, null, args, culture);
                    }
                }
                catch (TargetInvocationException e)
                {
                    Debug.Assert(e.InnerException != null, "Inner exception should not be null.");
                    if (e.InnerException != null)
                    {
                        throw e.InnerException;
                    }

                    throw;
                }
            }
            else
            {
                return InvokeHelper(name, bindingFlags | BindingFlags.InvokeMethod, args, culture);
            }
        }

        /// <summary>
        /// Gets an element of an array held in a field of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        /// <returns>
        /// The element at the specified indices.
        /// </returns>
        public object GetArrayElement(string name, params int[] indices)
        {
            return GetArrayElement(name, BindToEveryThing, indices);
        }

        /// <summary>
        /// Sets an element of an array held in a field of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        public void SetArrayElement(string name, object value, params int[] indices)
        {
            SetArrayElement(name, BindToEveryThing, value, indices);
        }

        /// <summary>
        /// Gets an element of an array held in a field of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        /// <returns>
        /// The element at the specified indices.
        /// </returns>
        public object GetArrayElement(string name, BindingFlags bindingFlags, params int[] indices)
        {
            Array arr = (Array)InvokeHelper(name, BindingFlags.GetField | bindingFlags, null, CultureInfo.InvariantCulture);
            return arr.GetValue(indices);
        }

        /// <summary>
        /// Sets an element of an array held in a field of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension.</param>
        public void SetArrayElement(string name, BindingFlags bindingFlags, object value, params int[] indices)
        {
            Array arr = (Array)InvokeHelper(name, BindingFlags.GetField | bindingFlags, null, CultureInfo.InvariantCulture);
            arr.SetValue(value, indices);
        }

        /// <summary>
        /// Gets the value of a field of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <returns>
        /// The value of the field.
        /// </returns>
        public object GetField(string name)
        {
            return GetField(name, BindToEveryThing);
        }

        /// <summary>
        /// Sets the value of a field of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="value">The value to set.</param>
        public void SetField(string name, object value)
        {
            SetField(name, BindToEveryThing, value);
        }

        /// <summary>
        /// Gets the value of a field of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <returns>
        /// The value of the field.
        /// </returns>
        public object GetField(string name, BindingFlags bindingFlags)
        {
            return InvokeHelper(name, BindingFlags.GetField | bindingFlags, null, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Sets the value of a field of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        public void SetField(string name, BindingFlags bindingFlags, object value)
        {
            InvokeHelper(name, BindingFlags.SetField | bindingFlags, new object[] { value }, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the value of a field or property of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <returns>
        /// The value of the field or property.
        /// </returns>
        public object GetFieldOrProperty(string name)
        {
            return GetFieldOrProperty(name, BindToEveryThing);
        }

        /// <summary>
        /// Sets the value of a field or property of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="value">The value to set.</param>
        public void SetFieldOrProperty(string name, object value)
        {
            SetFieldOrProperty(name, BindToEveryThing, value);
        }

        /// <summary>
        /// Gets the value of a field or property of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <returns>
        /// The value of the field or property.
        /// </returns>
        public object GetFieldOrProperty(string name, BindingFlags bindingFlags)
        {
            return InvokeHelper(name, BindingFlags.GetField | BindingFlags.GetProperty | bindingFlags, null, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Sets the value of a field or property of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        public void SetFieldOrProperty(string name, BindingFlags bindingFlags, object value)
        {
            InvokeHelper(name, BindingFlags.SetField | BindingFlags.SetProperty | bindingFlags, new object[] { value }, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the value of a property or indexer of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, params object[] args)
        {
            return GetProperty(name, null, args);
        }

        /// <summary>
        /// Gets the value of the property or indexer of the wrapped object that has the specified parameter types.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, Type[] parameterTypes, object[] args)
        {
            return GetProperty(name, BindToEveryThing, parameterTypes, args);
        }

        /// <summary>
        /// Sets the value of a property or indexer of the wrapped object.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, object value, params object[] args)
        {
            SetProperty(name, null, value, args);
        }

        /// <summary>
        /// Sets the value of the property or indexer of the wrapped object that has the specified parameter types.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, Type[] parameterTypes, object value, object[] args)
        {
            SetProperty(name, BindToEveryThing, value, parameterTypes, args);
        }

        /// <summary>
        /// Gets the value of a property or indexer of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetProperty(string name, BindingFlags bindingFlags, params object[] args)
        {
            return GetProperty(name, bindingFlags, null, args);
        }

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
            if (parameterTypes != null)
            {
                PropertyInfo pi = originalType.GetProperty(name, bindingFlags, null, null, parameterTypes, null);
                if (pi == null)
                {
                    throw new ArgumentException(
                        string.Format(CultureInfo.CurrentCulture, "The member specified ({0}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.", name));
                }

                return pi.GetValue(target, args);
            }
            else
            {
                return InvokeHelper(name, bindingFlags | BindingFlags.GetProperty, args, null);
            }
        }

        /// <summary>
        /// Sets the value of a property or indexer of the wrapped object, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        public void SetProperty(string name, BindingFlags bindingFlags, object value, params object[] args)
        {
            SetProperty(name, bindingFlags, value, null, args);
        }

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
            if (parameterTypes != null)
            {
                PropertyInfo pi = originalType.GetProperty(name, bindingFlags, null, null, parameterTypes, null);
                if (pi == null)
                {
                    throw new ArgumentException(
                        string.Format(CultureInfo.CurrentCulture, "The member specified ({0}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.", name));
                }

                pi.SetValue(target, value, args);
            }
            else
            {
                object[] pass = new object[(args?.Length ?? 0) + 1];
                pass[0] = value;
                args?.CopyTo(pass, 1);
                InvokeHelper(name, bindingFlags | BindingFlags.SetProperty, pass, null);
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

            string[] arr = access.Split('.');
            foreach (string str in arr)
            {
                if ((str.Length == 0) || (str.IndexOfAny(new char[] { ' ', '\t', '\n' }) != -1))
                {
                    throw new ArgumentException("Access string has invalid syntax.");
                }
            }
        }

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
            Debug.Assert(target != null, "Internal Error: Null reference is returned for internal object");

            // Invoke the actual Method
            try
            {
                return originalType.InvokeMember(name, bindingFlags, null, target, args, culture);
            }
            catch (TargetInvocationException e)
            {
                Debug.Assert(e.InnerException != null, "Inner exception should not be null.");
                if (e.InnerException != null)
                {
                    throw e.InnerException;
                }

                throw;
            }
        }

        private void ConstructFrom(object obj)
        {
            target = obj;
            originalType = obj.GetType();
        }

        private void BuildGenericMethodCacheForType(Type t)
        {
            Debug.Assert(t != null, "type should not be null.");
            methodCache = new Dictionary<string, LinkedList<MethodInfo>>();

            MethodInfo[] members = t.GetMethods(BindToEveryThing);
            LinkedList<MethodInfo> listByName; // automatically initialized to null

            foreach (MethodInfo member in members)
            {
                if (member.IsGenericMethod || member.IsGenericMethodDefinition)
                {
                    if (!GenericMethodCache.TryGetValue(member.Name, out listByName))
                    {
                        listByName = new LinkedList<MethodInfo>();
                        GenericMethodCache.Add(member.Name, listByName);
                    }

                    Debug.Assert(listByName != null, "list should not be null.");
                    listByName.AddLast(member);
                }
            }
        }

        /// <summary>
        /// Selects the generic method of <see cref="RealType"/> that best matches the specified name, parameter types, and type
        /// arguments.
        /// </summary>
        /// <param name="methodName">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order.</param>
        /// <param name="typeArguments">An array that contains the type arguments of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that filters the candidate methods.</param>
        /// <returns>
        /// The best matching method, or <see langword="null"/> when none matches.
        /// </returns>
        /// <exception cref="AmbiguousMatchException">Several methods without parameters match and their signatures differ.</exception>
        private MethodInfo GetGenericMethodFromCache(string methodName, Type[] parameterTypes, Type[] typeArguments, BindingFlags bindingFlags)
        {
            Debug.Assert(!string.IsNullOrEmpty(methodName), "Invalid method name.");
            Debug.Assert(parameterTypes != null, "Invalid parameter type array.");
            Debug.Assert(typeArguments != null, "Invalid type arguments array.");

            // Build a preliminary list of method candidates that contain roughly the same signature.
            var methodCandidates = GetMethodCandidates(methodName, parameterTypes, typeArguments, bindingFlags);

            // Search of ambiguous methods (methods with the same signature).
            MethodInfo[] finalCandidates = new MethodInfo[methodCandidates.Count];
            methodCandidates.CopyTo(finalCandidates, 0);

            if ((parameterTypes != null) && (parameterTypes.Length == 0))
            {
                for (int i = 0; i < finalCandidates.Length; i++)
                {
                    MethodInfo methodInfo = finalCandidates[i];

                    if (!RuntimeTypeHelper.CompareMethodSigAndName(methodInfo, finalCandidates[0]))
                    {
                        throw new AmbiguousMatchException();
                    }
                }

                // All the methods have the exact same name and sig so return the most derived one.
                return RuntimeTypeHelper.FindMostDerivedNewSlotMeth(finalCandidates, finalCandidates.Length) as MethodInfo;
            }

            // Now that we have a preliminary list of candidates, select the most appropriate one.
            return RuntimeTypeHelper.SelectMethod(finalCandidates, parameterTypes) as MethodInfo;
        }

        /// <summary>
        /// Gets the generic methods of <see cref="RealType"/> with the specified name whose type parameter and parameter counts
        /// match.
        /// </summary>
        /// <param name="methodName">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order.</param>
        /// <param name="typeArguments">An array that contains the type arguments of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values; with <see cref="BindingFlags.ExactBinding"/>, each non-generic parameter type must match exactly.</param>
        /// <returns>
        /// The candidate methods, which is empty when none matches.
        /// </returns>
        private LinkedList<MethodInfo> GetMethodCandidates(string methodName, Type[] parameterTypes, Type[] typeArguments, BindingFlags bindingFlags)
        {
            Debug.Assert(!string.IsNullOrEmpty(methodName), "methodName should not be null.");
            Debug.Assert(parameterTypes != null, "parameterTypes should not be null.");
            Debug.Assert(typeArguments != null, "typeArguments should not be null.");

            var methodCandidates = new LinkedList<MethodInfo>();
            if (!GenericMethodCache.TryGetValue(methodName, out var methods))
            {
                return methodCandidates;
            }

            Debug.Assert(methods != null, "methods should not be null.");

            foreach (var candidate in methods)
            {
                var paramMatch = true;
                var genericArgs = candidate.GetGenericArguments();
                if (genericArgs.Length != typeArguments.Length)
                {
                    continue;
                }

                // Since we can't just get the correct MethodInfo from Reflection,
                // we will just match the number of parameters, their order, and their type
                var methodCandidate = candidate;
                var candidateParams = methodCandidate.GetParameters();

                if (candidateParams.Length != parameterTypes.Length)
                {
                    continue;
                }

                // Exact binding
                if ((bindingFlags & BindingFlags.ExactBinding) != 0)
                {
                    var i = 0;

                    foreach (var candidateParam in candidateParams)
                    {
                        var sourceParameterType = parameterTypes[i++];
                        if (candidateParam.ParameterType.ContainsGenericParameters)
                        {
                            // Since we have a generic parameter here, just make sure the IsArray matches.
                            if (candidateParam.ParameterType.IsArray != sourceParameterType.IsArray)
                            {
                                paramMatch = false;
                                break;
                            }
                        }
                        else
                        {
                            if (candidateParam.ParameterType != sourceParameterType)
                            {
                                paramMatch = false;
                                break;
                            }
                        }
                    }

                    if (paramMatch)
                    {
                        methodCandidates.AddLast(methodCandidate);
                        continue;
                    }
                }
                else
                {
                    methodCandidates.AddLast(methodCandidate);
                }
            }

            return methodCandidates;
        }
    }

}
