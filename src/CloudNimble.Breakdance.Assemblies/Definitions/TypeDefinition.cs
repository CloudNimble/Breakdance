using System.Collections.Generic;
using System.Diagnostics;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Represents one type in a Public API report: its declaration, its attributes, and its members.
    /// </summary>
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TypeDefinition
    {

        #region Properties

        /// <summary>
        /// Gets the attributes applied to the type.
        /// </summary>
        /// <value>
        /// A list that contains the declaration of each attribute, such as <c>[System.SerializableAttribute]</c>. The list is
        /// empty when the type has no reported attributes.
        /// </value>
        public List<string> Attributes { get; private set; }

        /// <summary>
        /// Gets or sets the declaration of the type.
        /// </summary>
        /// <value>
        /// The C#-like declaration, such as <c>public sealed class MyLib.Widget : IDisposable</c>.
        /// </value>
        public string TypeName { get; set; }

        /// <summary>
        /// Gets the public and protected members of the type.
        /// </summary>
        /// <value>
        /// A list that contains one definition for each member. The list is empty when the type has no reported members.
        /// </value>
        public List<MemberDefinition> Members { get; private set; }

        /// <summary>
        /// Gets the text the debugger shows for the instance. A property ensures the text is compiled by the runtime rather than
        /// interpreted by the currently executing language.
        /// </summary>
        /// <value>
        /// The type's declaration with its attribute and member counts.
        /// </value>
        /// <remarks>
        /// See <see href="http://blogs.msdn.com/b/jaredpar/archive/2011/03/18/debuggerdisplay-attribute-best-practices.aspx">DebuggerDisplay attribute best practices</see>.
        /// </remarks>
        internal string DebuggerDisplay => $"TypeName: {TypeName}, AttributeCount: {Attributes.Count}, MemberCount: {Members.Count}";

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TypeDefinition"/> class with the specified declaration, attributes, and
        /// members.
        /// </summary>
        /// <param name="classDefinition">The C#-like declaration of the type.</param>
        /// <param name="attributes">The declarations of the type's attributes, or <see langword="null"/> for none.</param>
        /// <param name="members">The definitions of the type's members, or <see langword="null"/> for none.</param>
        public TypeDefinition(string classDefinition, List<string> attributes, List<MemberDefinition> members)
        {
            TypeName = classDefinition;
            Attributes = attributes ?? new List<string>();
            Members = members ?? new List<MemberDefinition>();
        }

        #endregion

    }

}