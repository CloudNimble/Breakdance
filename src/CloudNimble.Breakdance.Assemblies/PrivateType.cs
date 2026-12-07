// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;

namespace CloudNimble.Breakdance.Assemblies
{
    /// <summary>
    /// Provides access to the non-public static fields, properties, and methods of a type, so tests can reach members they
    /// could not otherwise call.
    /// </summary>
    /// <example>
    /// <code>
    /// var cache = new PrivateType(typeof(WidgetCache));
    /// cache.SetStaticField("_instance", null);
    /// var count = (int)cache.InvokeStatic("CountEntries");
    /// </code>
    /// </example>
    /// <remarks>
    /// This type originally shipped in <c>Microsoft.VisualStudio.TestTools.UnitTesting</c> and was removed from MSTest V2.
    /// Use <see cref="PrivateObject"/> for instance members.
    /// </remarks>
    public class PrivateType
    {
        /// <summary>
        /// Specifies the binding flags that find public and non-public, instance and static members, including inherited
        /// static members.
        /// </summary>
        private const BindingFlags BindToEveryThing = BindingFlags.Default
            | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;

        /// <summary>
        /// Represents the wrapped type.
        /// </summary>
        private Type type;

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateType"/> class that wraps the type with the specified name from the
        /// specified assembly.
        /// </summary>
        /// <param name="assemblyName">The name of the assembly to load.</param>
        /// <param name="typeName">The full name of the type.</param>
        /// <exception cref="TypeLoadException">The assembly does not contain a type named <paramref name="typeName"/>.</exception>
        public PrivateType(string assemblyName, string typeName)
        {
            Assembly asm = Assembly.Load(assemblyName);

            type = asm.GetType(typeName, true);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="PrivateType"/> class that wraps the specified type.
        /// </summary>
        /// <param name="type">The type to wrap.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
        public PrivateType(Type type)
        {
            this.type = type ?? throw new ArgumentNullException(nameof(type));
        }

        /// <summary>
        /// Gets the wrapped type.
        /// </summary>
        /// <value>
        /// The type whose static members are reached.
        /// </value>
        public Type ReferencedType => type;

        /// <summary>
        /// Invokes a static method of the wrapped type, selected by name and by the specified arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, params object[] args)
        {
            return InvokeStatic(name, null, args, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invokes the static method of the wrapped type that has the specified name and parameter types.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, Type[] parameterTypes, object[] args)
        {
            return InvokeStatic(name, parameterTypes, args, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invokes the generic static method of the wrapped type that has the specified name and parameter types, constructed
        /// with the specified type arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <param name="typeArguments">An array that contains the type arguments of the generic method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, Type[] parameterTypes, object[] args, Type[] typeArguments)
        {
            return InvokeStatic(name, BindToEveryThing, parameterTypes, args, CultureInfo.InvariantCulture, typeArguments);
        }

        /// <summary>
        /// Invokes a static method of the wrapped type, selected by name and by the specified arguments, converting the arguments
        /// with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, object[] args, CultureInfo culture)
        {
            return InvokeStatic(name, null, args, culture);
        }

        /// <summary>
        /// Invokes the static method of the wrapped type that has the specified name and parameter types, converting the
        /// arguments with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, Type[] parameterTypes, object[] args, CultureInfo culture)
        {
            return InvokeStatic(name, BindingFlags.InvokeMethod, parameterTypes, args, culture);
        }

        /// <summary>
        /// Invokes a static method of the wrapped type, searched for with the specified binding flags and selected by the
        /// specified arguments.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the method is searched for.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, BindingFlags bindingFlags, params object[] args)
        {
            return InvokeStatic(name, bindingFlags, null, args, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invokes the static method of the wrapped type that has the specified name and parameter types, searched for with the
        /// specified binding flags.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the method is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args)
        {
            return InvokeStatic(name, bindingFlags, parameterTypes, args, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Invokes a static method of the wrapped type, searched for with the specified binding flags and selected by the
        /// specified arguments, converting the arguments with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the method is searched for.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, BindingFlags bindingFlags, object[] args, CultureInfo culture)
        {
            return InvokeStatic(name, bindingFlags, null, args, culture);
        }

        /// <summary>
        /// Invokes the static method of the wrapped type that has the specified name and parameter types, searched for with the
        /// specified binding flags, converting the arguments with the specified culture.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the method is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, which selects the overload to call.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        public object InvokeStatic(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args, CultureInfo culture)
        {
            return InvokeStatic(name, bindingFlags, parameterTypes, args, culture, null);
        }

        /// <summary>
        /// Invokes the static method of the wrapped type that has the specified name and parameter types, searched for with the
        /// specified binding flags and constructed with the specified type arguments when it is generic.
        /// </summary>
        /// <param name="name">The name of the method.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the method is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the method's parameters, in order, or <see langword="null"/> to select the method by its arguments.</param>
        /// <param name="args">An array that contains the arguments to pass to the method.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <param name="typeArguments">An array that contains the type arguments of a generic method.</param>
        /// <returns>
        /// The value the method returns, or <see langword="null"/> for a method that returns <see langword="void"/>.
        /// </returns>
        /// <exception cref="ArgumentException">No static method of the wrapped type has the specified name and parameter types.</exception>
        public object InvokeStatic(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args, CultureInfo culture, Type[] typeArguments)
        {
            if (parameterTypes != null)
            {
                MethodInfo member = type.GetMethod(name, bindingFlags | BindToEveryThing | BindingFlags.Static, null, parameterTypes, null);
                if (member == null)
                {
                    throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, "The member specified ({0}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.", name));
                }

                try
                {
                    if (member.IsGenericMethodDefinition)
                    {
                        MethodInfo constructed = member.MakeGenericMethod(typeArguments);
                        return constructed.Invoke(null, bindingFlags, null, args, culture);
                    }
                    else
                    {
                        return member.Invoke(null, bindingFlags, null, args, culture);
                    }
                }
                catch (TargetInvocationException e)
                {
                    Debug.Assert(e.InnerException != null, "Inner Exception should not be null.");
                    if (e.InnerException != null)
                    {
                        throw e.InnerException;
                    }

                    throw;
                }
            }
            else
            {
                return InvokeHelperStatic(name, bindingFlags | BindingFlags.InvokeMethod, args, culture);
            }
        }

        /// <summary>
        /// Gets an element of an array held in a static field or property of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension; for <c>a[10][11]</c>, pass <c>10, 11</c>.</param>
        /// <returns>
        /// The element at the specified indices.
        /// </returns>
        public object GetStaticArrayElement(string name, params int[] indices)
        {
            return GetStaticArrayElement(name, BindToEveryThing, indices);
        }

        /// <summary>
        /// Sets an element of an array held in a static field or property of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension; for <c>a[10][11]</c>, pass <c>10, 11</c>.</param>
        public void SetStaticArrayElement(string name, object value, params int[] indices)
        {
            SetStaticArrayElement(name, BindToEveryThing, value, indices);
        }

        /// <summary>
        /// Gets an element of an array held in a static field or property of the wrapped type, searched for with the specified
        /// binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension; for <c>a[10][11]</c>, pass <c>10, 11</c>.</param>
        /// <returns>
        /// The element at the specified indices.
        /// </returns>
        public object GetStaticArrayElement(string name, BindingFlags bindingFlags, params int[] indices)
        {
            Array arr = (Array)InvokeHelperStatic(name, BindingFlags.GetField | BindingFlags.GetProperty | bindingFlags, null, CultureInfo.InvariantCulture);
            return arr.GetValue(indices);
        }

        /// <summary>
        /// Sets an element of an array held in a static field or property of the wrapped type, searched for with the specified
        /// binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property that holds the array.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="indices">An array that contains the zero-based index of the element in each dimension; for <c>a[10][11]</c>, pass <c>10, 11</c>.</param>
        public void SetStaticArrayElement(string name, BindingFlags bindingFlags, object value, params int[] indices)
        {
            Array arr = (Array)InvokeHelperStatic(name, BindingFlags.GetField | BindingFlags.GetProperty | BindingFlags.Static | bindingFlags, null, CultureInfo.InvariantCulture);
            arr.SetValue(value, indices);
        }

        /// <summary>
        /// Gets the value of a static field of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <returns>
        /// The value of the field.
        /// </returns>
        public object GetStaticField(string name)
        {
            return GetStaticField(name, BindToEveryThing);
        }

        /// <summary>
        /// Sets the value of a static field of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="value">The value to set.</param>
        public void SetStaticField(string name, object value)
        {
            SetStaticField(name, BindToEveryThing, value);
        }

        /// <summary>
        /// Gets the value of a static field of the wrapped type, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the field is searched for.</param>
        /// <returns>
        /// The value of the field.
        /// </returns>
        public object GetStaticField(string name, BindingFlags bindingFlags)
        {
            return InvokeHelperStatic(name, BindingFlags.GetField | BindingFlags.Static | bindingFlags, null, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Sets the value of a static field of the wrapped type, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the field is searched for.</param>
        /// <param name="value">The value to set.</param>
        public void SetStaticField(string name, BindingFlags bindingFlags, object value)
        {
            InvokeHelperStatic(name, BindingFlags.SetField | bindingFlags | BindingFlags.Static, new[] { value }, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the value of a static field or property of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <returns>
        /// The value of the field or property.
        /// </returns>
        public object GetStaticFieldOrProperty(string name)
        {
            return GetStaticFieldOrProperty(name, BindToEveryThing);
        }

        /// <summary>
        /// Sets the value of a static field or property of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="value">The value to set.</param>
        public void SetStaticFieldOrProperty(string name, object value)
        {
            SetStaticFieldOrProperty(name, BindToEveryThing, value);
        }

        /// <summary>
        /// Gets the value of a static field or property of the wrapped type, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <returns>
        /// The value of the field or property.
        /// </returns>
        public object GetStaticFieldOrProperty(string name, BindingFlags bindingFlags)
        {
            return InvokeHelperStatic(name, BindingFlags.GetField | BindingFlags.GetProperty | BindingFlags.Static | bindingFlags, null, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Sets the value of a static field or property of the wrapped type, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the field or property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for.</param>
        /// <param name="value">The value to set.</param>
        public void SetStaticFieldOrProperty(string name, BindingFlags bindingFlags, object value)
        {
            InvokeHelperStatic(name, BindingFlags.SetField | BindingFlags.SetProperty | bindingFlags | BindingFlags.Static, new[] { value }, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the value of a static property or indexer of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="args">An array that contains the index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetStaticProperty(string name, params object[] args)
        {
            return GetStaticProperty(name, BindToEveryThing, args);
        }

        /// <summary>
        /// Sets the value of a static property or indexer of the wrapped type.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        public void SetStaticProperty(string name, object value, params object[] args)
        {
            SetStaticProperty(name, BindToEveryThing, value, null, args);
        }

        /// <summary>
        /// Sets the value of the static property or indexer of the wrapped type that has the specified parameter types.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        public void SetStaticProperty(string name, object value, Type[] parameterTypes, object[] args)
        {
            SetStaticProperty(name, BindingFlags.SetProperty, value, parameterTypes, args);
        }

        /// <summary>
        /// Gets the value of a static property or indexer of the wrapped type, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the property is searched for.</param>
        /// <param name="args">An array that contains the index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        public object GetStaticProperty(string name, BindingFlags bindingFlags, params object[] args)
        {
            return GetStaticProperty(name, BindingFlags.GetProperty | BindingFlags.Static | bindingFlags, null, args);
        }

        /// <summary>
        /// Gets the value of the static property or indexer of the wrapped type that has the specified parameter types, searched
        /// for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the property is searched for.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        /// <returns>
        /// The value of the property.
        /// </returns>
        /// <exception cref="ArgumentException">No static property of the wrapped type has the specified name and parameter types.</exception>
        public object GetStaticProperty(string name, BindingFlags bindingFlags, Type[] parameterTypes, object[] args)
        {
            if (parameterTypes != null)
            {
                PropertyInfo pi = type.GetProperty(name, bindingFlags | BindingFlags.Static, null, null, parameterTypes, null);
                if (pi == null)
                {
                    throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, "The member specified ({0}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.", name));
                }

                return pi.GetValue(null, args);
            }
            else
            {
                return InvokeHelperStatic(name, bindingFlags | BindingFlags.GetProperty, args, null);
            }
        }

        /// <summary>
        /// Sets the value of a static property or indexer of the wrapped type, searched for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the property is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="args">An array that contains the zero-based index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        public void SetStaticProperty(string name, BindingFlags bindingFlags, object value, params object[] args)
        {
            SetStaticProperty(name, bindingFlags, value, null, args);
        }

        /// <summary>
        /// Sets the value of the static property or indexer of the wrapped type that has the specified parameter types, searched
        /// for with the specified binding flags.
        /// </summary>
        /// <param name="name">The name of the property.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the property is searched for.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="parameterTypes">An array that contains the types of the indexer's parameters, in order, or <see langword="null"/> to find the property by name.</param>
        /// <param name="args">An array that contains the index values of an indexer, or <see langword="null"/> for a property that is not indexed.</param>
        /// <exception cref="ArgumentException">No static property of the wrapped type has the specified name and parameter types.</exception>
        public void SetStaticProperty(string name, BindingFlags bindingFlags, object value, Type[] parameterTypes, object[] args)
        {
            if (parameterTypes != null)
            {
                PropertyInfo pi = type.GetProperty(name, bindingFlags | BindingFlags.Static, null, null, parameterTypes, null);
                if (pi == null)
                {
                    throw new ArgumentException(
                        string.Format(CultureInfo.CurrentCulture, "The member specified ({0}) could not be found. You might need to regenerate your private accessor, or the member may be private and defined on a base class. If the latter is true, you need to pass the type that defines the member into PrivateObject's constructor.", name));
                }

                pi.SetValue(null, value, args);
            }
            else
            {
                object[] pass = new object[(args?.Length ?? 0) + 1];
                pass[0] = value;
                args?.CopyTo(pass, 1);
                InvokeHelperStatic(name, bindingFlags | BindingFlags.SetProperty, pass, null);
            }
        }

        /// <summary>
        /// Invokes a static member of the wrapped type, rethrowing the exception the member throws instead of a
        /// <see cref="TargetInvocationException"/>.
        /// </summary>
        /// <param name="name">The name of the member.</param>
        /// <param name="bindingFlags">A bitwise combination of the enumeration values that specifies how the member is searched for and what is done with it.</param>
        /// <param name="args">An array that contains the arguments to pass to the member.</param>
        /// <param name="culture">The culture used to convert the arguments.</param>
        /// <returns>
        /// The value the member returns.
        /// </returns>
        private object InvokeHelperStatic(string name, BindingFlags bindingFlags, object[] args, CultureInfo culture)
        {
            try
            {
                return type.InvokeMember(name, bindingFlags | BindToEveryThing | BindingFlags.Static, null, null, args, culture);
            }
            catch (TargetInvocationException e)
            {
                Debug.Assert(e.InnerException != null, "Inner Exception should not be null.");
                if (e.InnerException != null)
                {
                    throw e.InnerException;
                }

                throw;
            }
        }
    }
}
