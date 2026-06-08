using System;
using System.Collections.Generic;

namespace Lab5_Patterns
{
    // =========================================================================
    // ЭТАП 1. ПАТТЕРН «КОМПОНОВЩИК» (COMPOSITE)
    // =========================================================================

    // Абстрактный компонент файловой системы
    public abstract class FileSystemItem
    {
        public string Name { get; set; }

        protected FileSystemItem(string name)
        {
            Name = name;
        }

        public abstract long GetSize();
        public abstract void Add(FileSystemItem item);
        public abstract void Remove(FileSystemItem item);
        public abstract FileSystemItem? GetChild(int index);
    }

    // Лист (Единичный узел) - Файл
    public class File : FileSystemItem
    {
        private long _size;
        public byte[] Content { get; set; } = Array.Empty<byte>();

        public File(string name, long size) : base(name)
        {
            _size = size;
        }

        // У файла контент можно инициализировать текстом для удобства демонстрации
        public File(string name, string textContent) : base(name)
        {
            Content = System.Text.Encoding.UTF8.GetBytes(textContent);
            _size = Content.Length;
        }

        public override long GetSize() => _size;

        // Файл не может иметь детей, генерируем исключения как на Этапе 1 (стр. 4 ПДФ)
        public override void Add(FileSystemItem item) =>
            throw new InvalidOperationException("Файл не может содержать вложенные элементы.");

        public override void Remove(FileSystemItem item) =>
            throw new InvalidOperationException("Файл не содержит вложенных элементов.");

        public override FileSystemItem? GetChild(int index) =>
            throw new InvalidOperationException("Файл не имеет дочерних элементов.");
    }

    // Компоновщик (Составной узел) - Папка
    public class Folder : FileSystemItem
    {
        private readonly List<FileSystemItem> _nodes = new();

        public Folder(string name) : base(name) { }

        // Рекурсивный подсчет размера всех вложенных файлов и папок
        public override long GetSize()
        {
            long totalSize = 0;
            foreach (var node in _nodes)
            {
                totalSize += node.GetSize();
            }
            return totalSize;
        }

        public override void Add(FileSystemItem item) => _nodes.Add(item);

        public override void Remove(FileSystemItem item) => _nodes.Remove(item);

        public override FileSystemItem? GetChild(int index)
        {
            if (index >= 0 && index < _nodes.Count)
                return _nodes[index];
            return null;
        }
    }

    // =========================================================================
    // ЭТАП 2. ПАТТЕРН «АДАПТЕР» (ADAPTER)
    // =========================================================================

    // Целевой интерфейс (Target) для работы с файловыми системами
    public interface IFileSystem
    {
        List<string> ListItems(string path);
        byte[] ReadFile(string path);
        void WriteFile(string path, byte[] data);
        void DeleteItem(string path);
    }

    // Адаптер объектов (Object Adapter)
    // Адаптирует нашу иерархию Компоновщика (FileSystemItem) под интерфейс IFileSystem
    public class FileSystemAdapter : IFileSystem
    {
        private readonly Folder _root;

        public FileSystemAdapter(Folder root)
        {
            _root = root;
        }

        // Вспомогательный метод для рекурсивного поиска элемента по абсолютному пути
        private FileSystemItem? FindItemByPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path == "/" || path == _root.Name)
                return _root;

            var parts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

            // Если путь начинается с имени корневой директории, отбрасываем первый элемент
            int startIndex = 0;
            if (parts.Length > 0 && parts[0] == _root.Name)
            {
                startIndex = 1;
            }

            FileSystemItem current = _root;

            for (int i = startIndex; i < parts.Length; i++)
            {
                if (current is Folder folder)
                {
                    FileSystemItem? found = null;
                    int childIndex = 0;
                    while (true)
                    {
                        try
                        {
                            var child = folder.GetChild(childIndex++);
                            if (child == null) break;
                            if (child.Name == parts[i])
                            {
                                found = child;
                                break;
                            }
                        }
                        catch { break; }
                    }

                    if (found == null) return null;
                    current = found;
                }
                else
                {
                    return null; // Файл не может иметь вложенных путей
                }
            }

            return current;
        }

        public List<string> ListItems(string path)
        {
            var item = FindItemByPath(path);
            var result = new List<string>();

            if (item is Folder folder)
            {
                int i = 0;
                while (true)
                {
                    try
                    {
                        var child = folder.GetChild(i++);
                        if (child == null) break;

                        // Формируем абсолютный путь для дочернего элемента
                        string normalizedPath = path.TrimEnd('/');
                        result.Add($"{normalizedPath}/{child.Name}");
                    }
                    catch { break; }
                }
            }
            return result;
        }

        public byte[] ReadFile(string path)
        {
            var item = FindItemByPath(path);
            if (item is File file)
            {
                return file.Content;
            }
            throw new Exception($"Файл по пути {path} не найден.");
        }

        // Метод записи умеет автоматически рекурсивно создавать папки при записи пути
        public void WriteFile(string path, byte[] data)
        {
            var parts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;

            int startIndex = 0;
            if (parts[0] == _root.Name) startIndex = 1;

            Folder currentFolder = _root;

            // Проходим по всем частям пути кроме последней (имя файла) и создаем папки, если их нет
            for (int i = startIndex; i < parts.Length - 1; i++)
            {
                string folderName = parts[i];
                FileSystemItem? found = null;
                int j = 0;

                while (true)
                {
                    try
                    {
                        var child = currentFolder.GetChild(j++);
                        if (child == null) break;
                        if (child.Name == folderName && child is Folder)
                        {
                            found = child;
                            break;
                        }
                    }
                    catch { break; }
                }

                if (found == null)
                {
                    var newFolder = new Folder(folderName);
                    currentFolder.Add(newFolder);
                    currentFolder = newFolder;
                }
                else
                {
                    currentFolder = (Folder)found;
                }
            }

            string fileName = parts[parts.Length - 1];

            // Если файл с таким именем уже существовал в этой папке, удаляем его
            int k = 0;
            FileSystemItem? existing = null;
            while (true)
            {
                try
                {
                    var child = currentFolder.GetChild(k++);
                    if (child == null) break;
                    if (child.Name == fileName)
                    {
                        existing = child;
                        break;
                    }
                }
                catch { break; }
            }

            if (existing != null)
            {
                currentFolder.Remove(existing);
            }

            // Добавляем новый файл
            var newFile = new File(fileName, data.Length) { Content = data };
            currentFolder.Add(newFile);
        }

        public void DeleteItem(string path)
        {
            var item = FindItemByPath(path);
            if (item == null || item == _root) return;

            var lastSlash = path.LastIndexOf('/');
            string parentPath = lastSlash <= 0 ? "/" : path.Substring(0, lastSlash);

            var parent = FindItemByPath(parentPath);
            if (parent is Folder folder)
            {
                folder.Remove(item);
            }
        }
    }

    // =========================================================================
    // ЭТАП 3. ПАТТЕРН «ФАСАД» (FACADE)
    // =========================================================================

    // Фасад для простой синхронизации папок и бэкапов
    public class SyncFacade
    {
        private readonly IFileSystem _sourceFS;
        private readonly IFileSystem _targetFS;

        public SyncFacade(IFileSystem source, IFileSystem target)
        {
            _sourceFS = source;
            _targetFS = target;
        }

        // Синхронизация файлов из одной директории в другую
        public void SyncFolder(string sourcePath, string targetPath)
        {
            Console.WriteLine($"[Фасад] Синхронизация папки: {sourcePath} -> {targetPath}");

            var items = _sourceFS.ListItems(sourcePath);
            foreach (var itemPath in items)
            {
                var name = itemPath.Substring(itemPath.LastIndexOf('/') + 1);

                try
                {
                    // Пробуем прочитать элемент как файл
                    byte[] data = _sourceFS.ReadFile(itemPath);
                    string targetFilePath = $"{targetPath.TrimEnd('/')}/{name}";
                    _targetFS.WriteFile(targetFilePath, data);
                    Console.WriteLine($"  -> Скопирован файл: {name}");
                }
                catch
                {
                    // Если это папка, рекурсивно вызываем синхронизацию подпапок
                    string sourceSubFolder = itemPath;
                    string targetSubFolder = $"{targetPath.TrimEnd('/')}/{name}";
                    SyncFolder(sourceSubFolder, targetSubFolder);
                }
            }
            Console.WriteLine("[Фасад] Синхронизация завершена успешно.");
        }

        // Резервное копирование с обработкой исключений
        public void Backup(string sourcePath, string backupPath)
        {
            Console.WriteLine($"\n[Фасад] Запуск резервного копирования...");
            try
            {
                SyncFolder(sourcePath, backupPath);
                Console.WriteLine("[Фасад] Резервная копия создана.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Фасад] Ошибка резервного копирования: {ex.Message}");
            }
        }
    }

    // =========================================================================
    // ТОЧКА ВХОДА (ТЕСТИРОВАНИЕ)
    // =========================================================================
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // --- 1. ТЕСТИРОВАНИЕ КОМПОНОВЩИКА ---
            Console.WriteLine("=== ЭТАП 1. ПАТТЕРН КОМПОНОВЩИК ===");

            Folder localRoot = new Folder("LocalRoot");
            Folder documents = new Folder("Documents");
            Folder music = new Folder("Music");

            File doc1 = new File("resume.txt", "Это контент моего резюме..."); // ~26 байт
            File doc2 = new File("notes.docx", 1500); // Создание файла по размеру (1500 байт)
            File song = new File("song.mp3", 5000);   // Создание файла по размеру (5000 байт)

            documents.Add(doc1);
            documents.Add(doc2);
            music.Add(song);

            localRoot.Add(documents);
            localRoot.Add(music);

            Console.WriteLine($"Размер корневой папки 'LocalRoot': {localRoot.GetSize()} байт");


            // --- 2. ТЕСТИРОВАНИЕ АДАПТЕРА ---
            Console.WriteLine("\n=== ЭТАП 2. ПАТТЕРН АДАПТЕР ===");

            IFileSystem localFS = new FileSystemAdapter(localRoot);

            Console.WriteLine("Содержимое папки /LocalRoot/Documents:");
            var docItems = localFS.ListItems("/LocalRoot/Documents");
            foreach (var item in docItems)
            {
                Console.WriteLine($"  - {item}");
            }

            // Чтение данных через Адаптер
            byte[] fileContent = localFS.ReadFile("/LocalRoot/Documents/resume.txt");
            string text = System.Text.Encoding.UTF8.GetString(fileContent);
            Console.WriteLine($"Содержимое файла resume.txt: \"{text}\"");


            // --- 3. ТЕСТИРОВАНИЕ ФАСАДА (ОБЛАКО И СИНХРОНИЗАЦИЯ) ---
            Console.WriteLine("\n=== ЭТАП 3. ПАТТЕРН ФАСАД ===");

            // Создаем симуляцию облачного хранилища (пустая папка "CloudRoot")
            Folder cloudRoot = new Folder("CloudRoot");
            IFileSystem cloudFS = new FileSystemAdapter(cloudRoot);

            // Инициализируем Фасад, передавая ему два разных адаптера файловых систем
            SyncFacade syncService = new SyncFacade(localFS, cloudFS);

            // Вызываем синхронизацию папки документов в облако
            syncService.SyncFolder("/LocalRoot/Documents", "/CloudRoot/CloudDocs");

            // Проверяем, появились ли файлы в облаке
            Console.WriteLine("\nПроверка файлов в облачном хранилище (/CloudRoot/CloudDocs):");
            var cloudItems = cloudFS.ListItems("/CloudRoot/CloudDocs");
            foreach (var item in cloudItems)
            {
                Console.WriteLine($"  - {item}");
            }

            // Проверка бэкапа всей локальной структуры
            syncService.Backup("/LocalRoot", "/CloudRoot/Backup_Local");

            Console.WriteLine("\nРабота завершена. Для выхода нажмите любую клавишу...");
            Console.ReadKey();
        }
    }
}