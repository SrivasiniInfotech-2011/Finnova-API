namespace Finnova.Service.Authorization;

public enum ProgramAccessAction
{
    Query = 0,
    Add = 1,
    Modify = 2,
    Delete = 3,
    Menu = 4 // Assignment presence grants menu access regardless of CRUD flags.
}
