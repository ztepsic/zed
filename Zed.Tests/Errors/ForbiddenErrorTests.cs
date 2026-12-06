using AutoFixture.Xunit2;
using Xunit;
using Zed.Errors;

namespace Zed.Tests.Errors {
    public class ForbiddenErrorTests {

        [Theory, AutoData]
        public void Ctor_WithMessage_SetsMessageAndNoCode(string message) {
            // Act
            var error = new ForbiddenError(message);

            // Assert
            Assert.Equal(message, error.Message);
            Assert.Null(error.Code);
        }

        [Theory, AutoData]
        public void Ctor_WithCodeAndMessage_SetsCodeAndMessage(int code, string message) {
            // Act
            var error = new ForbiddenError(code, message);

            // Assert
            Assert.Equal(code, error.Code);
            Assert.Equal(message, error.Message);
        }

        [Theory, AutoData]
        public void ToErrorException_ReturnsAppErrorException(string message) {
            // Act
            var exception = new ForbiddenError(message).ToErrorException();

            // Assert
            Assert.IsType<ForbiddenError>(Assert.IsType<AppErrorException>(exception).AppError);
        }

    }
}
