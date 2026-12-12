# PLC configuration

PlantLogger uses Modbus TCP client reads. Default port 502 and Unit ID 1 are starting values only. Enter the Siemens S7-1200's actual reachable IP address and connection/request/reconnect timeout values on the PLC configuration screen. **Test connection** performs a Modbus read, not only a TCP socket connection.

## Siemens S7-1200 requirements

An S7-1200 does not automatically expose every process value through Modbus. The PLC project must implement and enable the appropriate Siemens Modbus TCP server functionality, map the intended memory areas, set a Unit ID, and make the server reachable. Depending on CPU/firmware and TIA Portal version, this may require a Siemens Modbus server instruction/block and configured connection resources.

Coordinate with the PLC programmer to verify:

- CPU model, firmware, TIA Portal project, and server block configuration.
- PLC IP/subnet, port, Unit ID, routing, firewall rules, and client access restrictions.
- Register area, reference numbering, zero-based protocol offsets, data types, signedness, scaling, and byte/word ordering.
- Safe read rates and register ranges.

No PLC write functionality is implemented. Do not enable production logging until the actual PLC has been tested and register mappings are verified.
