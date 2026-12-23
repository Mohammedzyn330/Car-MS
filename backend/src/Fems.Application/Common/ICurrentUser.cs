namespace Fems.Application.Common;

public interface ICurrentUser
{
    /// <summary>Null when nobody is signed in, for example in a background job.</summary>
    long? UserId { get; }
}
