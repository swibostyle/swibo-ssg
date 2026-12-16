namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// What an endpoint answers with. Create one with <see cref="Results"/>.
/// </summary>
/// <remarks>
/// The rendering module only knows how to write the results that <see cref="Results"/> creates:
/// <see cref="PageResult"/>, <see cref="NotFoundResult"/> and <see cref="ResponseResult"/>. A test can look into those.
/// </remarks>
public interface IResult
{
}
