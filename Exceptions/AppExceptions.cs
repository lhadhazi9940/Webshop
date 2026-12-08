namespace Webshop.Exceptions;

public class NotFoundException(string message) : Exception(message) { }

public class BusinessRuleException(string message) : Exception(message) { }

public class InvalidCredentialsException() : Exception("Hibás e-mail cím vagy jelszó.") { }
