using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Blazor.Components
{

    /// <summary>
    /// A probe component that restores and persists a string through <see cref="PersistentComponentState"/> so a vendor
    /// can assert prerendered-state helpers.
    /// </summary>
    /// <example>
    /// <code>
    /// TestSetup();
    /// var state = AddPersistentComponentState();
    /// state.Persist(PersistentMessageComponent.PersistenceKey, "from-prerender");
    /// var cut = Render&lt;PersistentMessageComponent&gt;();
    /// cut.Instance.Message == "from-prerender";
    /// </code>
    /// </example>
    public class PersistentMessageComponent : ComponentBase
    {

        #region Fields

        /// <summary>
        /// The persistence key this probe reads and writes.
        /// </summary>
        public const string PersistenceKey = "msg";

        #endregion

        #region Properties

        /// <summary>
        /// The message restored from persistent state, or <c>fresh</c> when nothing was stored.
        /// </summary>
        public string Message { get; private set; } = "fresh";

        /// <summary>
        /// The persistent component state store.
        /// </summary>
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
