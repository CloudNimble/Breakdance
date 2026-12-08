using CloudNimble.Breakdance.Assemblies;

namespace System.Reflection
{

    /// <summary>
    /// Provides methods that determine whether a member is visible to derived types. This class cannot be inherited.
    /// </summary>
    public static class Breakdance_Assemblies_MethodBaseExtensions
    {

        /// <summary>
        /// Determines whether a constructor is protected and can be called from a derived type.
        /// </summary>
        /// <param name="info">The constructor to check.</param>
        /// <param name="type">The type that declares the constructor.</param>
        /// <returns>
        /// <see langword="true"/> if the constructor is <c>protected</c>, <c>protected internal</c>, or <c>private protected</c>
        /// and <paramref name="type"/> is not a sealed class; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="info"/> is <see langword="null"/>.</exception>
        public static bool IsProtected(this ConstructorInfo info, Type type)
        {
            Ensure.ArgumentNotNull(info, nameof(info));
            return IsProtectedInternal(info, type);
        }

        /// <summary>
        /// Determines whether a field is protected and can be accessed from a derived type.
        /// </summary>
        /// <param name="info">The field to check.</param>
        /// <param name="type">The type that declares the field.</param>
        /// <returns>
        /// <see langword="true"/> if the field is <c>protected</c>, <c>protected internal</c>, or <c>private protected</c> and
        /// <paramref name="type"/> is not a sealed class; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="info"/> or <paramref name="type"/> is <see langword="null"/>.</exception>
        public static bool IsProtected(this FieldInfo info, Type type)
        {
            Ensure.ArgumentNotNull(info, nameof(info));
            Ensure.ArgumentNotNull(type, nameof(type));

            return !type.IsSealedClass() && (info.IsFamily || info.IsFamilyAndAssembly || info.IsFamilyOrAssembly);
        }

        /// <summary>
        /// Determines whether a method is protected and can be called from a derived type.
        /// </summary>
        /// <param name="info">The method to check.</param>
        /// <param name="type">The type that declares the method.</param>
        /// <returns>
        /// <see langword="true"/> if the method is <c>protected</c>, <c>protected internal</c>, or <c>private protected</c> and
        /// <paramref name="type"/> is not a sealed class; otherwise, <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="info"/> is <see langword="null"/>.</exception>
        public static bool IsProtected(this MethodInfo info, Type type)
        {
            Ensure.ArgumentNotNull(info, nameof(info));
            return IsProtectedInternal(info, type);
        }

        /// <summary>
        /// Determines whether a method or constructor is protected and can be called from a derived type.
        /// </summary>
        /// <param name="info">The method or constructor to check.</param>
        /// <param name="type">The type that declares the member.</param>
        /// <returns>
        /// <see langword="true"/> if the member is protected and <paramref name="type"/> is not a sealed class; otherwise,
        /// <see langword="false"/>.
        /// </returns>
        private static bool IsProtectedInternal(this MethodBase info, Type type)
        {
            return !type.IsSealedClass() && (info.IsFamily || info.IsFamilyAndAssembly || info.IsFamilyOrAssembly);
        }

        /// <summary>
        /// Determines whether a type is a sealed class.
        /// </summary>
        /// <param name="type">The type to check.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="type"/> is a sealed class; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsSealedClass(this Type type)
        {
            return type.IsClass && type.IsSealed;
        }

    }

}