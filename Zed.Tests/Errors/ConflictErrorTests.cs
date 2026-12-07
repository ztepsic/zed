using AutoFixture.Xunit2;
using Xunit;
using Zed.Errors;

namespace Zed.Tests.Errors {
    public class ConflictErrorTests {

        [Theory, AutoData]
        public void Ctor_WithMessage_SetsMessageAndNoCode(string message) {
            // Act
            var error = new ConflictError(message);

            // Assert
            Assert.Equal(message, error.Message);
            Assert.Null(error.Code);
        }

        [Theory, AutoData]
        public void Ctor_WithCodeAndMessage_SetsCodeAndMessage(int code, string message) {
            // Act
            var error = new ConflictError(code, message);

            // Assert
            Assert.Equal(code, error.Code);
            Assert.Equal(message, error.Message);
        }

        [Theory, AutoData]
        public void ToErrorException_ReturnsAppErrorException(string message) {
            // Act
            var exception = new ConflictError(message).ToErrorException();

            // Assert
            Assert.IsType<ConflictError>(Assert.IsType<AppErrorException>(exception).AppError);
        }

    }
}
