using System;
using System.Collections.Generic;
using System.Text;
using Trusted_Attendance.Models.Database.Domain_Models;

namespace Trusted_Attendance.Models.View_Models;

public record CompoundSessionDto(ushort Order, SessionDto SessionInfo, DateTime JoiningTime) {
    public string SessionDescription => SessionInfo.GetDescription(JoiningTime);
}
