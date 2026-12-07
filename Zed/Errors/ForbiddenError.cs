namespace Zed.Errors {
    /// <summary>
    /// Represents an error where the caller isn't allowed to do what the request asks.
    /// </summary>
    /// <remarks>
    /// The error doesn't name a transport status, so the application stays transport-neutral. The web layer
    /// maps it to 403 Forbidden.
    /// </remarks>
    public class ForbiddenError : AppError {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of <see cref="ForbiddenError"/> with a message.
        /// </summary>
        /// <param name="message">The error message.</param>
        public ForbiddenError(string message) : base(message) { }

        /// <summary>
        /// Initializes a new instance of <see cref="ForbiddenError"/> with an application error code and a message.
        /// </summary>
        /// <param name="code">The application error code.</param>
        /// <param name="message">The error message.</param>
        public ForbiddenError(int code, string message) : base(code, message) { }

        #endregion

    }
}
