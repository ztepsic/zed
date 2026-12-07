namespace Zed.Errors {
    /// <summary>
    /// Represents an error where the requested resource doesn't exist.
    /// </summary>
    /// <remarks>
    /// The error doesn't name a transport status, so the application stays transport-neutral. The web layer
    /// maps it to 404 Not Found.
    /// </remarks>
    public class NotFoundError : AppError {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of <see cref="NotFoundError"/> with a message.
        /// </summary>
        /// <param name="message">The error message.</param>
        public NotFoundError(string message) : base(message) { }

        /// <summary>
        /// Initializes a new instance of <see cref="NotFoundError"/> with an application error code and a message.
        /// </summary>
        /// <param name="code">The application error code.</param>
        /// <param name="message">The error message.</param>
        public NotFoundError(int code, string message) : base(code, message) { }

        #endregion

    }
}
