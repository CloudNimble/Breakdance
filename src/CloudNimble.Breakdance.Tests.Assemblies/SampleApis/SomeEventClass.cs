using System;

namespace CloudNimble.Breakdance.Tests.Assemblies.SampleApis
{

    /// <summary>
    /// Events of each visibility, for the Public API report tests.
    /// </summary>
    public class SomeEventClass
    {

        #region Events

#pragma warning disable CS0067 // The events exist only to be read through reflection.
        /// <summary>
        /// A public event.
        /// </summary>
        public event EventHandler Changed;

        /// <summary>
        /// A public virtual event.
        /// </summary>
        public virtual event EventHandler Replaced;

        /// <summary>
        /// A protected event.
        /// </summary>
        protected event EventHandler Inherited;

        private event EventHandler Hidden;
#pragma warning restore CS0067

        #endregion

    }

}
