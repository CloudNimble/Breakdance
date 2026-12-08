using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents an <see cref="HttpMessageHandler"/> that answers every request with a <see langword="null"/> response.
    /// </summary>
    public class NullResponseHandler : HttpMessageHandler
    {

        #region Private Methods

        /// <summary>
        /// Answers the request with no response.
        /// </summary>
        /// <param name="request">The request to answer.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A completed task that holds <see langword="null"/>.
        /// </returns>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult<HttpResponseMessage>(null);
        }

        #endregion

    }

}
