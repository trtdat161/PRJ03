namespace PRJ03.Api.Exceptions;

public class NotFoundException(string message) : Exception(message);
public class ConflictException(string message) : Exception(message);
public class BusinessRuleException(string message) : Exception(message);
public class UnauthorizedException(string message) : Exception(message);
