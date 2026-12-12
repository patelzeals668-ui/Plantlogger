using PlantLogger.Domain.Entities;
using PlantLogger.Domain.ValueObjects;

namespace PlantLogger.Domain.Interfaces;

public interface IRegisterDecoder
{
    int GetRegisterCount(Enums.RegisterDataType dataType);
    DecodedValue Decode(PlcRegisterMapping mapping, ushort[] registers);
}
