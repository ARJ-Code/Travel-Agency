using System.Net;

namespace TravelAgency.Core;

public class ApiResponse<T>
{
    public ApiResponse(HttpStatusCode status, string message = "")
    {
        Message = message;
        Status = status;
    }

    public ApiResponse(T value)
    {
        Value = value;
        Message = "Ok";
        Status = HttpStatusCode.OK;
    }

    public HttpStatusCode Status { get; }

    public string Message { get; }

    public T? Value { get; set; }

    public bool Ok => (int)Status is >= 200 and < 300;

    public ApiResponse<T1> ConvertApiResponse<T1>()
    {
        return new ApiResponse<T1>(Status, Message);
    }

    public ApiResponse ConvertApiResponse()
    {
        return new ApiResponse(Status, Message);
    }
}

public class ApiResponse
{
    public ApiResponse(HttpStatusCode status, string message = "")
    {
        Message = message;
        Status = status;
    }

    public ApiResponse()
    {
        Status = HttpStatusCode.OK;
        Message = "Ok";
    }

    public HttpStatusCode Status { get; }

    public string Message { get; }

    public bool Ok => (int)Status is >= 200 and < 300;

    public ApiResponse<T> ConvertApiResponse<T>()
    {
        return new ApiResponse<T>(Status, Message);
    }
}

public class NotFound : ApiResponse
{
    public NotFound(string message = "") : base(HttpStatusCode.NotFound, message)
    {
    }
}

public class BadRequest : ApiResponse
{
    public BadRequest(string message = "") : base(HttpStatusCode.BadRequest, message)
    {
    }
}

public class NotFound<T> : ApiResponse<T>
{
    public NotFound(string message = "") : base(HttpStatusCode.NotFound, message)
    {
    }
}

public class BadRequest<T> : ApiResponse<T>
{
    public BadRequest(string message = "") : base(HttpStatusCode.BadRequest, message)
    {
    }
}

// the user is authenticated (the endpoints check the token) but cannot do it
public class Forbidden<T> : ApiResponse<T>
{
    public Forbidden(string message = "") : base(HttpStatusCode.Forbidden, message)
    {
    }
}

public class Forbidden : ApiResponse
{
    public Forbidden(string message = "") : base(HttpStatusCode.Forbidden, message)
    {
    }
}
public class Conflict : ApiResponse
{
    public Conflict(string message = "") : base(HttpStatusCode.Conflict, message)
    {
    }
}

public class Conflict<T> : ApiResponse<T>
{
    public Conflict(string message = "") : base(HttpStatusCode.Conflict, message)
    {
    }
}
