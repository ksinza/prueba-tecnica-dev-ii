namespace PruebaTecnica.Application.Exceptions;

// Excepciones de aplicación: la API las traduce a 404, 409 y 400 (ver ApiExceptionHandler).
public class NotFoundException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

public class ValidationException(string message) : Exception(message);

public class UnauthorizedException(string message) : Exception(message);
