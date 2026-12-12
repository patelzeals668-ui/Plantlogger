# Register mapping

Mappings are configured independently from the PLC network connection. Add a parameter name, display name, unit, function code 03/04, address, address convention, data type, word order, byte order, scale, and offset. Formula: `EngineeringValue = RawValue × ScalingFactor + Offset`.

## Address conventions

- **Protocol zero-based offset:** address sent to NModbus directly (0–65535).
- **Modbus reference:** holding references 40001–49999 or input references 30001–39999; the converter translates them to zero-based offsets. It also accepts bare 0–9999 values for the reference convention as protocol offsets, so prefer the explicit zero-based choice when entering a wire offset.

Do not treat reference numbers and protocol offsets as interchangeable. Confirm whether the PLC programmer's address is a reference or an offset.

## Decoder configuration

Int16/UInt16 use one register; Int32/UInt32/Float32 use two; Int64/UInt64/Float64 use four. Boolean reads bit 0 of one register. Word order selects high-word-first or low-word-first for multi-register values. Byte order controls byte order within each 16-bit word.

Seeded Temperature, Pressure, Flow Rate, and Motor Speed rows are editable examples. Their addresses are explicitly unverified. Hardware mode excludes unverified mappings from acquisition until **Test read** succeeds. Test the final data type, ordering, scaling, unit, and engineering value with the programmer.
