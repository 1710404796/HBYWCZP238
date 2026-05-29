namespace HBYWCZP238.Service
{
    public interface IHBECSServiceFactory
    {
        HBECSService Create(string name);
    }
}