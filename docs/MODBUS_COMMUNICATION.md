# Modbus communication

`NModbusClient`, `ModbusConnectionService`, and `RegisterReader` provide Modbus TCP connection and function 03/04 reads. `RegisterAddressConverter` handles displayed references versus protocol offsets. `RegisterDecoder` decodes signed/unsigned integers, floating-point, Boolean, byte order, word order, scaling, and offset.

Register reads are grouped only for compatible function codes and contiguous register ranges, with a 125-register request cap. No write operation is exposed. Connection tests make a real Modbus read. If a PLC endpoint is configured but its S7-1200 Modbus server is not active or not mapped, the test fails with the underlying operator-facing communication error.

The simulator is a development/test implementation and is not evidence that a specific PLC configuration works. Real PLC commissioning must verify addressing, representation, network availability, timeouts, values, and safe polling frequency.
