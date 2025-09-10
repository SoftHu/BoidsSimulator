using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;


public interface IBoidsStrategy
{
    public BoidsStrategy BoidsStrategy { get; }
    public void Initialize(BoidsContext context);
    public void Update(float deltaTime);
    public IEnumerator CleanupCoroutine();
    public void Cleanup();
}

public class BoidsContext
{
    public BoidsSettings _settings;
    private IBoidsStrategy _currentStrategy;
    private static Dictionary<BoidsStrategy, IBoidsStrategy> strategyMap = new();
    bool initialized;
    public BoidsContext(BoidsSettings settings)
    {
        _settings = settings;
        InitializeStrategyMap();
    }

    private void InitializeStrategyMap()
    {
        if (strategyMap.Count > 0) return;
        Assembly assembly = Assembly.GetExecutingAssembly();
        Type[] types = assembly.GetTypes();

        foreach (Type type in types)
        {
            if (typeof(IBoidsStrategy).IsAssignableFrom(type) && !type.IsAbstract)
            {
                IBoidsStrategy strategy = (IBoidsStrategy)Activator.CreateInstance(type);
                PropertyInfo property = type.GetProperty("BoidsStrategy");
                if (property != null)
                {
                    BoidsStrategy key = (BoidsStrategy)property.GetValue(strategy);
                    strategyMap[key] = strategy;
                }
            }
        }
    }

    public IEnumerator SetStrategy(BoidsStrategy boidsStrategy)
    {
        initialized = false;
        if (_currentStrategy != null)
        {
            _currentStrategy.Cleanup();
            yield return _currentStrategy.CleanupCoroutine();
        }
        _currentStrategy = GetStrategyByType(boidsStrategy);
        _currentStrategy.Initialize(this);
        initialized = true;
    }

    public IBoidsStrategy GetStrategyByType(BoidsStrategy boidsStrategy)
    {
        if (strategyMap.TryGetValue(boidsStrategy, out var strategy))
            return strategy;

        return strategyMap[BoidsStrategy.Default];
    }

    public void Update(float deltaTime)
    {
        if (!initialized)
            return;

        _currentStrategy?.Update(deltaTime);
    }   

    public void Cleanup()
    {
        _currentStrategy?.Cleanup();
    }
}