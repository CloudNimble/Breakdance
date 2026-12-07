using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;

namespace Microsoft.Extensions.DependencyInjection
{

    /// <summary>
    /// Provides methods that write <see cref="ServiceDescriptor"/> lists as readable logs. This class cannot be inherited.
    /// </summary>
    public static class ServiceDescriptorExtensions
    {

        /// <summary>
        /// Writes a list of service descriptors as aligned columns, one line per descriptor.
        /// </summary>
        /// <param name="list">The descriptors to write, or <see langword="null"/>.</param>
        /// <returns>
        /// The lifetime, service type, implementation type, and implementation factory of each descriptor, or an empty string when
        /// <paramref name="list"/> is <see langword="null"/> or empty.
        /// </returns>
        internal static string ToDetailedString(this List<ServiceDescriptor> list)
        {
            if (list == null || list.Count == 0)
            {
                return string.Empty;
            }

            var serviceTypeLength = list.Select(c => c.ServiceType.ToString().Length).OrderByDescending(c => c).First();
            var implementationTypeLength = list.Select(c => c.ImplementationType?.ToString()?.Length ?? 0).OrderByDescending(c => c).First();

            var sb = new StringBuilder();

            list.ForEach(c => {
                sb.Append($"Lifetime: {c.Lifetime,-9}  |  ServiceType: ");
                sb.AppendFormat(GetFormatString(0, -serviceTypeLength), c.ServiceType.ToString());
                sb.Append("  |  ImplementationType: ");
                sb.AppendFormat(GetFormatString(0, -implementationTypeLength), c.ImplementationType?.ToString() ?? "None");
                sb.Append($"  |  ImplementationFactory: {FuncToString(c.ImplementationFactory)}\n");
            });
            return sb.ToString();
        }

        /// <summary>
        /// Writes an implementation factory as text.
        /// </summary>
        /// <param name="func">The factory, or <see langword="null"/>.</param>
        /// <returns>
        /// The text of an expression that refers to the factory, or <c>None</c> when <paramref name="func"/> is
        /// <see langword="null"/>.
        /// </returns>
        private static string FuncToString(Func<IServiceProvider, object> func)
        {
            if (func == null)
            {
                return "None";
            }
            Expression<Func<IServiceProvider, object>> expression = (x) => func;
            return expression.Body.ToString();
        }

        /// <summary>
        /// Creates a composite format item that pads an argument to a fixed width.
        /// </summary>
        /// <param name="index">The zero-based index of the argument to format.</param>
        /// <param name="spacing">The width to pad to; a negative width left-aligns the argument.</param>
        /// <returns>
        /// The format item, such as <c>{0, -20}</c>.
        /// </returns>
        private static string GetFormatString(int index, int spacing)
        {
            var test = $"{{{index}, {spacing}}}";
            return test;
        }

    }

}
