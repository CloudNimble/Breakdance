using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// Represents a probe component that restores and persists a string through <see cref="PersistentComponentState"/>, so component vendors
    /// can verify the prerendered-state helpers.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// var state = AddPersistentComponentState();
    /// state.Persist(PersistentMessageComponent.PersistenceKey, "from-prerender");
    /// var cut = Render&lt;PersistentMessageComponent&gt;();
    /// cut.Instance.Message.Should().Be("from-prerender");
    /// </code>
    /// </example>
    public class PersistentMessageComponent : ComponentBase
    {

        #region Fields

        /// <summary>
        /// Represents the persistence key the probe reads and writes.
        /// </summary>
        public const string PersistenceKey = "msg";

        #endregion

        #region Properties

        /// <summary>
        /// Gets the message restored from persistent state.
        /// </summary>
        /// <value>
        /// The restored message, or <c>fresh</c> when nothing was stored.
        /// </value>
        public string Message { get; private set; } = "fresh";

        /// <summary>
        /// Gets or sets the persistent component state store.
        /// </summary>
        /// <value>
        /// The injected <see cref="PersistentComponentState"/>.
        /// </value>
        [Inject]
        public PersistentComponentState State { get; set; } = null!;

        #endregion

        #region Private Methods

        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Message);
        }

        /// <inheritdoc />
        protected override void OnInitialized()
        {
            State.RegisterOnPersisting(() =>
            {
                State.PersistAsJson(PersistenceKey, Message);
                return Task.CompletedTask;
            });

            if (State.TryTakeFromJson<string>(PersistenceKey, out var restored) && restored is not null)
            {
                Message = restored;
            }
        }

        #endregion

    }

}
