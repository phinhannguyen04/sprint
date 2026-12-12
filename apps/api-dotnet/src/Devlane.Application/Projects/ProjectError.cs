namespace Devlane.Application.Projects;

public enum ProjectError
{
    NotFound, Forbidden, MemberNotFound, InviteNotFound, InvalidRole, IdentifierTooLong, InvalidNetwork, InvalidArchiveIn, InvalidCloseIn,
    StateNotFound, InvalidStateGroup, LabelNotFound,
    FavWorkspace, FavForbidden, FavNotFound, FavBadEntity, FavBadParent, FavBadName,
}
