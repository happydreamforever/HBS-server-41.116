import csv

class GameObject:
    def __init__(self, Name:str, data:list):
        self.data = data

class CSV:
    def __init__(self,type_id:int):
        self.rows = []
        self.type_id = type_id

    def readCSVFile(self, filename):
        super().__init__()
        with open(filename,"rt",encoding="utf-8") as f:
            reader = csv.reader(f,delimiter=",")
            for row in reader:
                self.rows.append(row)

        self.header = self.rows[0]
        self.header_datatype = dict(map(lambda a,b:(a,b),self.header, self.rows[1]))
        
        self.rows = self.rows[2:] # 前2个为header，要去除
        
        global_id_counter = self.type_id * 1000000
        for ri in range(len(self.rows)):
            self.rows[ri] = dict(map(lambda a,b:(a,b), self.header, self.rows[ri]))
            
            if self.rows[ri]["Name"] != "":
                last_name = self.rows[ri]["Name"]
                last_name_level = 0
                self.rows[ri]["__name"] = last_name
                self.rows[ri]["__level"] = last_name_level
                self.rows[ri]["__global_id"] = global_id_counter
                last_global_id = global_id_counter
                global_id_counter += 1
            else:
                last_name_level += 1
                self.rows[ri]["__name"] = last_name
                self.rows[ri]["__level"] = last_name_level
                self.rows[ri]["__global_id"] = last_global_id
            
            for key in self.rows[ri]:
                if key[:2]=="__": # 不处理内部key
                    continue
                if self.rows[ri][key]=="": #不处理空字符串
                    continue

                if self.header_datatype[key] == "String":
                    pass
                elif self.header_datatype[key] == "int":
                    try:
                        self.rows[ri][key] = int(self.rows[ri][key])
                    except ValueError as e:
                        raise Exception(f"第 {ri} 行 {key} 的值的数据类型与表头上的数据类型 int 不一致。")
                elif self.header_datatype[key] == "boolean":
                    if self.rows[ri][key].lower() == "true":
                        self.rows[ri][key] = True
                    elif self.rows[ri][key].lower() == "false":
                        self.rows[ri][key] = False
                    else:
                        raise Exception(f"第 {ri} 行 {key} 的值的数据类型与表头上的数据类型 boolean 不一致。")
                else:
                    pass
    
    def getGameObjectDataByName(self, name:str, key:str, level:int=0):
        "如果在该GameObject未使用该key，则返回空字符串；如果GameObject不存在，返回None；如果key不存在，抛出异常。"
        if self.header.count(key)==0:
            raise Exception(f"key `{key}` 不存在。")
        result = None
        for ri in range(len(self.rows)):
            if self.rows[ri]["__name"] == name:
                if self.rows[ri][key] != "":
                    last_value = self.rows[ri][key]
                if self.rows[ri]["__level"] == level:
                    result = self.rows[ri][key]
                
        return result

    def getGameObjectDataByGlobalID(self, global_id:int, key:str, level:int=0):
        "如果在该GameObject未使用该key，则返回空字符串；如果GameObject不存在，返回None；如果key不存在，抛出异常。"
        if self.header.count(key)==0:
            raise Exception(f"key `{key}` 不存在。")
        result = None
        for ri in range(len(self.rows)):
            if self.rows[ri]["__global_id"] == global_id:
                if self.rows[ri][key] != "":
                    last_value = self.rows[ri][key]
                if self.rows[ri]["__level"] == level:
                    result = self.rows[ri][key]
                
        return result



aaa = CSV(1)
aaa.readCSVFile("buildings.csv")
test = aaa.getGameObjectDataByGlobalID(1000001,"SpawnChaaaardasdacter",1)
print(test)
input()
