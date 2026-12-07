using System.Collections.Generic;

namespace CloudNimble.Breakdance.Assemblies
{

    /// <summary>
    /// Represents one member of a type in a Public API report: its declaration and its attributes.
    /// </summary>
    public class MemberDefinition
    {

        #region Properties

        /// <summary>
        /// Gets the attributes applied to the member.
        /// </summary>
        /// <value>
        /// A list that contains the declaration of each attribute, such as <c>[System.ObsoleteAttribute]</c>. The list is empty
        /// when the member has no reported attributes.
        /// </value>
        public List<string> Attributes { get; private set; }

        /// <summary>
        /// Gets or sets the declaration of the member.
        /// </summary>
        /// <value>
        /// The C#-like declaration, such as <c>public int Count(string value)</c>.
        /// </value>
        public string MemberName { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="MemberDefinition"/> class with the specified declaration and attributes.
        /// </summary>
        /// <param name="member">The C#-like declaration of the member.</param>
        /// <param name="attributes">The declarations of the member's attributes, or <see langword="null"/> for none.</param>
        public MemberDefinition(string member, List<string> attributes)
        {
            MemberName = member;
            Attributes = attributes ?? new List<string>();
        }

        #endregion

    }
}
