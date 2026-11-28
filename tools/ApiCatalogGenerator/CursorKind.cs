namespace ApiCatalogGenerator;

internal enum CursorKind : uint
{
    Struct = 2,
    Union = 3,
    Class = 4,
    Enum = 5,
    Field = 6,
    EnumConstant = 7,
    Function = 8,
    Variable = 9,
    Parameter = 10,
    Typedef = 20,
    Method = 21,
    Namespace = 22,
    Linkage = 23,
    Constructor = 24,
    Destructor = 25,
    Conversion = 26,
    FunctionTemplate = 30,
    ClassTemplate = 31,
    ClassTemplateSpecialization = 32,
    TypeAlias = 36,
    BaseSpecifier = 44,
    TranslationUnit = 350,
    Macro = 501,
    TypeAliasTemplate = 601
}
