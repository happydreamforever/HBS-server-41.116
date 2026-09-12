import os,json

for walking in os.walk("."):
    file_list = walking[2]
for filename in file_list:
    if filename[-5:]==".json":
        with open(filename,"r",encoding="utf-8") as f:
            dic = json.load(f)
        for bi in range(len(dic["home"]["buildings"])):
            if dic["home"]["buildings"][bi].get("data")==1000102:
                print(f'{json.dumps(dic["home"]["buildings"][bi],indent=4,separators=(",",":"))}\t{filename}')
'''
for filename in file_list:
    with open(filename,"r",encoding="utf-8") as f:
        dic = json.load(f)
    print(f'{len(dic["home"]["resource_ships"])}\t{filename}')
'''
