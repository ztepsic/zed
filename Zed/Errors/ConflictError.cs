namespace Zed.Errors {
    /// <summary>
    /// Represents an error where the request conflicts with the current state, such as a duplicate or a
    /// concurrent change.
    /// </summary>
    /// <remarks>
    /// The error doesn't name a transport status, so the application stays transport-neutral. The web layer
    /// maps it to 409 Conflict.
    /// </remarks>
    public class ConflictError : AppError {

        #region Constructors

        /// <summary>
        /// Initializes a new instance of <see cref="ConflictError"/> with a message.
        /// </summary>
        /// <param name="message">The error message.</param>
        public ConflictError(string message) : base(message) { }

        /// <summary>
        /// Initializes a new instance of <see cref="ConflictError"/> with an application error code and a message.
        /// </summary>
        /// <param name="code">The application error code.</param>
        /// <param name="message">The error message.</param>
        public ConflictError(int code, string message) : base(code, message) { }

        #endregion

    }
}
