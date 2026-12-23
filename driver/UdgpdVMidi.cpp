// UdgpdVMidi - experimental virtual MIDI loopback driver for UDGPD+.
//
// A root-enumerated PortCls MIDI miniport. It exposes one MIDI filter
// named "UDGPD" with a render pin and a capture pin connected by an
// in-driver ring buffer: bytes an application writes with midiOut come
// back out of the capture pin, where another application (VRChat) reads
// them with midiIn. This is the same shape as a loopMIDI port, written
// from scratch against the documented PortCls miniport interfaces
// (IMiniportMidi / IMiniportMidiStream / IPortMidi).
//
// STATUS: EXPERIMENTAL. This source has not been compiled with the WDK
// or loaded on a real system yet. Kernel code can bugcheck the machine.
// Test in a VM with test signing first; do not install on a daily-use
// PC until it has survived VM testing. See README.md in this folder and
// docs/DRIVER.md for build, signing and install procedures.

#include <ntddk.h>
#include <portcls.h>
#include <ksmedia.h>

#define UDGPD_POOL_TAG 'gpdU'
#define UDGPD_RING_SIZE 65536

// Kernel-mode new/delete backed by non-paged pool.
void* __cdecl operator new(size_t size)
{
	return ExAllocatePool2(POOL_FLAG_NON_PAGED, size, UDGPD_POOL_TAG);
}

void __cdecl operator delete(void* p)
{
	if (p != nullptr)
	{
		ExFreePoolWithTag(p, UDGPD_POOL_TAG);
	}
}

void __cdecl operator delete(void* p, size_t)
{
	operator delete(p);
}

namespace
{

// ------------------------------------------------------------------
// Shared loopback state: one ring buffer for the whole filter.
// ------------------------------------------------------------------
struct LoopbackBuffer
{
	KSPIN_LOCK Lock;
	UCHAR Data[UDGPD_RING_SIZE];
	ULONG Head; // next write position
	ULONG Tail; // next read position
	ULONG Count;

	void Init()
	{
		KeInitializeSpinLock(&Lock);
		Head = Tail = Count = 0;
	}

	// Returns bytes accepted. Excess bytes are dropped: for a control
	// stream, fresh values matter more than a complete backlog.
	ULONG Write(const UCHAR* src, ULONG length)
	{
		KIRQL oldIrql;
		KeAcquireSpinLock(&Lock, &oldIrql);
		ULONG accepted = 0;
		while (accepted < length && Count < UDGPD_RING_SIZE)
		{
			Data[Head] = src[accepted++];
			Head = (Head + 1) % UDGPD_RING_SIZE;
			Count++;
		}
		KeReleaseSpinLock(&Lock, oldIrql);
		return accepted;
	}

	ULONG Read(UCHAR* dst, ULONG length)
	{
		KIRQL oldIrql;
		KeAcquireSpinLock(&Lock, &oldIrql);
		ULONG read = 0;
		while (read < length && Count > 0)
		{
			dst[read++] = Data[Tail];
			Tail = (Tail + 1) % UDGPD_RING_SIZE;
			Count--;
		}
		KeReleaseSpinLock(&Lock, oldIrql);
		return read;
	}
};

LoopbackBuffer g_Buffer;

// ------------------------------------------------------------------
// Filter descriptor: pin 0 = render (midiOut side, data flows in),
// pin 1 = capture (midiIn side, data flows out).
// ------------------------------------------------------------------
const KSDATARANGE g_MidiDataRange =
{
	sizeof(KSDATARANGE),
	0,
	0,
	0,
	STATIC_KSDATAFORMAT_TYPE_MUSIC,
	STATIC_KSDATARANGE_SUBTYPE_MIDI,
	STATIC_KSDATAFORMAT_SPECIFIER_NONE,
};

const PKSDATARANGE g_MidiDataRanges[] = { &g_MidiDataRange };

const PCPIN_DESCRIPTOR g_Pins[] =
{
	{
		1, 1, 0, nullptr,
		{
			nullptr, 0, nullptr, 0,
			ARRAYSIZE(g_MidiDataRanges), g_MidiDataRanges,
			KSPIN_DATAFLOW_IN,
			KSPIN_COMMUNICATION_SINK,
			&KSCATEGORY_RENDER,
			&PINNAME_RENDER,
			{ 0 },
		},
	},
	{
		1, 1, 0, nullptr,
		{
			nullptr, 0, nullptr, 0,
			ARRAYSIZE(g_MidiDataRanges), g_MidiDataRanges,
			KSPIN_DATAFLOW_OUT,
			KSPIN_COMMUNICATION_SOURCE,
			&KSCATEGORY_CAPTURE,
			&PINNAME_CAPTURE,
			{ 0 },
		},
	},
};

const GUID g_Categories[] =
{
	STATIC_KSCATEGORY_AUDIO,
	STATIC_KSCATEGORY_RENDER,
	STATIC_KSCATEGORY_CAPTURE,
};

const PCFILTER_DESCRIPTOR g_FilterDescriptor =
{
	0, // Version
	nullptr, // ComponentId
	ARRAYSIZE(g_Pins), g_Pins,
	0, nullptr, // Nodes
	0, nullptr, // Connections
	ARRAYSIZE(g_Categories), g_Categories,
};

// ------------------------------------------------------------------
// Stream object (one per pin instance).
// ------------------------------------------------------------------
class MidiStream : public IMiniportMidiStream
{
public:
	MidiStream(BOOLEAN capture, IPortMidi* port, IServiceGroup* serviceGroup)
		: RefCount(1), Capture(capture), Port(port), ServiceGroup(serviceGroup)
	{
		if (Port != nullptr)
		{
			Port->AddRef();
		}
		if (ServiceGroup != nullptr)
		{
			ServiceGroup->AddRef();
		}
	}

	~MidiStream()
	{
		if (Port != nullptr)
		{
			Port->Release();
		}
		if (ServiceGroup != nullptr)
		{
			ServiceGroup->Release();
		}
	}

	STDMETHODIMP QueryInterface(REFIID iid, PVOID* object) override
	{
		if (object == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		if (IsEqualGUIDAligned(iid, IID_IUnknown)
			|| IsEqualGUIDAligned(iid, IID_IMiniportMidiStream))
		{
			*object = static_cast<IMiniportMidiStream*>(this);
			AddRef();
			return STATUS_SUCCESS;
		}
		*object = nullptr;
		return STATUS_NOINTERFACE;
	}

	STDMETHODIMP_(ULONG) AddRef() override
	{
		return static_cast<ULONG>(InterlockedIncrement(&RefCount));
	}

	STDMETHODIMP_(ULONG) Release() override
	{
		LONG count = InterlockedDecrement(&RefCount);
		if (count == 0)
		{
			delete this;
		}
		return static_cast<ULONG>(count);
	}

	// Capture side: hand buffered bytes to the port driver.
	STDMETHODIMP Read(PVOID buffer, ULONG bufferLength, PULONG bytesRead) override
	{
		if (!Capture || buffer == nullptr || bytesRead == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		*bytesRead = g_Buffer.Read(static_cast<UCHAR*>(buffer), bufferLength);
		return STATUS_SUCCESS;
	}

	// Render side: take bytes from the port driver into the ring and
	// tell the port that capture data is available.
	STDMETHODIMP Write(PVOID buffer, ULONG bytesToWrite, PULONG bytesWritten) override
	{
		if (Capture || buffer == nullptr || bytesWritten == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		*bytesWritten = g_Buffer.Write(static_cast<const UCHAR*>(buffer), bytesToWrite);
		if (*bytesWritten > 0 && Port != nullptr && ServiceGroup != nullptr)
		{
			Port->Notify(ServiceGroup);
		}
		return STATUS_SUCCESS;
	}

	STDMETHODIMP SetFormat(PKSDATAFORMAT /*dataFormat*/) override
	{
		return STATUS_SUCCESS;
	}

	STDMETHODIMP SetState(KSSTATE /*state*/) override
	{
		return STATUS_SUCCESS;
	}

private:
	LONG RefCount;
	BOOLEAN Capture;
	IPortMidi* Port;
	IServiceGroup* ServiceGroup;
};

// ------------------------------------------------------------------
// Miniport object.
// ------------------------------------------------------------------
class MidiMiniport : public IMiniportMidi, public IServiceSink
{
public:
	MidiMiniport()
		: RefCount(1), Port(nullptr), ServiceGroup(nullptr)
	{
	}

	~MidiMiniport()
	{
		if (ServiceGroup != nullptr)
		{
			ServiceGroup->Release();
		}
		if (Port != nullptr)
		{
			Port->Release();
		}
	}

	STDMETHODIMP QueryInterface(REFIID iid, PVOID* object) override
	{
		if (object == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		if (IsEqualGUIDAligned(iid, IID_IUnknown)
			|| IsEqualGUIDAligned(iid, IID_IMiniport)
			|| IsEqualGUIDAligned(iid, IID_IMiniportMidi))
		{
			*object = static_cast<IMiniportMidi*>(this);
			AddRef();
			return STATUS_SUCCESS;
		}
		if (IsEqualGUIDAligned(iid, IID_IServiceSink))
		{
			*object = static_cast<IServiceSink*>(this);
			AddRef();
			return STATUS_SUCCESS;
		}
		*object = nullptr;
		return STATUS_NOINTERFACE;
	}

	STDMETHODIMP_(ULONG) AddRef() override
	{
		return static_cast<ULONG>(InterlockedIncrement(&RefCount));
	}

	STDMETHODIMP_(ULONG) Release() override
	{
		LONG count = InterlockedDecrement(&RefCount);
		if (count == 0)
		{
			delete this;
		}
		return static_cast<ULONG>(count);
	}

	// IMiniport
	STDMETHODIMP GetDescription(PPCFILTER_DESCRIPTOR* description) override
	{
		if (description == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		*description = const_cast<PCFILTER_DESCRIPTOR*>(&g_FilterDescriptor);
		return STATUS_SUCCESS;
	}

	STDMETHODIMP DataRangeIntersection(
		ULONG /*pinId*/,
		PKSDATARANGE dataRange,
		PKSDATARANGE /*matchingDataRange*/,
		ULONG outputBufferLength,
		PVOID resultantFormat,
		PULONG resultantFormatLength) override
	{
		if (dataRange == nullptr || resultantFormatLength == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		if (!IsEqualGUIDAligned(dataRange->MajorFormat, KSDATAFORMAT_TYPE_MUSIC)
			|| !IsEqualGUIDAligned(dataRange->SubFormat, KSDATARANGE_SUBTYPE_MIDI))
		{
			return STATUS_NO_MATCH;
		}
		*resultantFormatLength = sizeof(KSDATAFORMAT);
		if (outputBufferLength == 0 || resultantFormat == nullptr)
		{
			return STATUS_BUFFER_OVERFLOW;
		}
		if (outputBufferLength < sizeof(KSDATAFORMAT))
		{
			return STATUS_BUFFER_TOO_SMALL;
		}
		PKSDATAFORMAT format = static_cast<PKSDATAFORMAT>(resultantFormat);
		RtlZeroMemory(format, sizeof(KSDATAFORMAT));
		format->FormatSize = sizeof(KSDATAFORMAT);
		format->MajorFormat = KSDATAFORMAT_TYPE_MUSIC;
		format->SubFormat = KSDATARANGE_SUBTYPE_MIDI;
		format->Specifier = KSDATAFORMAT_SPECIFIER_NONE;
		return STATUS_SUCCESS;
	}

	// IMiniportMidi
	STDMETHODIMP Init(
		PUNKNOWN /*unknownAdapter*/,
		PRESOURCELIST /*resourceList*/,
		PPORTMIDI port,
		PSERVICEGROUP* serviceGroup) override
	{
		if (port == nullptr || serviceGroup == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		Port = port;
		Port->AddRef();

		NTSTATUS status = PcNewServiceGroup(&ServiceGroup, nullptr);
		if (!NT_SUCCESS(status))
		{
			return status;
		}
		ServiceGroup->AddMember(static_cast<IServiceSink*>(this));
		*serviceGroup = ServiceGroup;
		ServiceGroup->AddRef();
		return STATUS_SUCCESS;
	}

	STDMETHODIMP NewStream(
		PMINIPORTMIDISTREAM* stream,
		PUNKNOWN /*outerUnknown*/,
		POOL_TYPE /*poolType*/,
		ULONG /*pin*/,
		BOOLEAN capture,
		PKSDATAFORMAT /*dataFormat*/) override
	{
		if (stream == nullptr)
		{
			return STATUS_INVALID_PARAMETER;
		}
		MidiStream* newStream = new MidiStream(capture, Port, ServiceGroup);
		if (newStream == nullptr)
		{
			return STATUS_INSUFFICIENT_RESOURCES;
		}
		*stream = newStream;
		return STATUS_SUCCESS;
	}

	// IServiceSink: the port driver calls this when it wants service.
	// Capture data is pulled through Read(), so there is nothing to do.
	STDMETHODIMP_(void) RequestService() override
	{
	}

private:
	LONG RefCount;
	IPortMidi* Port;
	IServiceGroup* ServiceGroup;
};

// ------------------------------------------------------------------
// Adapter start: create miniport + PortCls MIDI port, register the
// subdevice under the name UDGPD (this becomes the WinMM device name
// via the INF FriendlyName for the same reference string).
// ------------------------------------------------------------------
NTSTATUS StartDevice(PDEVICE_OBJECT deviceObject, PIRP /*irp*/, PRESOURCELIST /*resourceList*/)
{
	MidiMiniport* miniport = new MidiMiniport();
	if (miniport == nullptr)
	{
		return STATUS_INSUFFICIENT_RESOURCES;
	}

	PPORT port = nullptr;
	NTSTATUS status = PcNewPort(&port, CLSID_PortMidi);
	if (NT_SUCCESS(status))
	{
		status = port->Init(
			deviceObject,
			nullptr, // Irp
			static_cast<IMiniportMidi*>(miniport),
			nullptr, // UnknownAdapter
			nullptr); // ResourceList
	}
	if (NT_SUCCESS(status))
	{
		status = PcRegisterSubdevice(
			deviceObject,
			const_cast<PWCHAR>(L"UDGPD"),
			static_cast<IMiniportMidi*>(miniport));
	}

	if (port != nullptr)
	{
		port->Release();
	}
	miniport->Release();
	return status;
}

NTSTATUS AddDevice(PDRIVER_OBJECT driverObject, PDEVICE_OBJECT physicalDeviceObject)
{
	return PcAddAdapterDevice(
		driverObject,
		physicalDeviceObject,
		StartDevice,
		0, // MaxObjectSize
		0); // DeviceExtensionSize
}

} // namespace

extern "C" NTSTATUS DriverEntry(PDRIVER_OBJECT driverObject, PUNICODE_STRING registryPath)
{
	g_Buffer.Init();
	return PcInitializeAdapterDriver(driverObject, registryPath, AddDevice);
}
