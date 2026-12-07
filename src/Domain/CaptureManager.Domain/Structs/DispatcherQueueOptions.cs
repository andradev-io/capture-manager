using CaptureManager.Domain.Enums;

namespace CaptureManager.Domain.Structs
{
    public struct DispatcherQueueOptions
    {
        public int DwSize;
        public DispatcherqueueThreadType ThreadType;
        public DispatcherqueueThreadApartmentType ApartmentType;
    }
}