namespace Trusted_Attendance.Models.Database.Domain_Models;

public sealed record OrderedDto<TDto>(ushort Order, TDto Dto);