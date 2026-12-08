using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CloudNimble.Breakdance.Tests.Assemblies.Fixtures
{

    /// <summary>
    /// Represents an <see cref="HttpMessageHandler"/> that answers every request with the same text, without calling the
    /// network.
    /// </summary>
    public class FixedResponseHandler : HttpMessageHandler
    {

        #region Fields

        /// <summary>
        /// Represents the text of every response.
        /// </summary>
        private readonly string _content;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the number of requests the handler has answered.
        /// </summary>
        /// <value>
        /// The number of calls to <see cref="SendAsync"/>.
        /// </value>
        public int RequestCount { get; private set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="FixedResponseHandler"/> class that answers with the specified text.
        /// </summary>
        /// <param name="content">The text of every response.</param>
        public FixedResponseHandler(string content)
        {
            _content = content;
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Answers the request with a <see cref="HttpStatusCode.OK"/> response that holds the fixed text.
        /// </summary>
        /// <param name="request">The request to answer.</param>
        /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
        /// <returns>
        /// A completed task that holds the response.
        /// </returns>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_content, Encoding.UTF8)
            };

            return Task.FromResult(response);
        }

        #endregion

    }

}
